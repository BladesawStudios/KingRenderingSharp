using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Content.Graphics.Ubos;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Games.Totk.Deferred.PassIds;
using KingRenderingSharp.Games.Totk.Deferred.Resolve;
using KingRenderingSharp.Games.Totk.Effects;
using KingRenderingSharp.Games.Totk.Sky.Precompute;
using KingRenderingSharp.Games.Totk.Stages;
using KingRenderingSharp.Games.Totk.Ubos;

namespace KingRenderingSharp.Games.Totk.Deferred.PreShading;

/// <summary>
/// Runs the game's own <c>preshading_chara</c> and <c>preshading_field</c>, with their leaf, entrance and water variants, over the pixels the passes they
/// serve light, in place of the approximated sun shadow, fog, misc and light buffers there. They need the shadow cascades, so a frame without them keeps
/// the approximation.
/// </summary>
/// <remarks>
/// They run once the approximated buffers are drawn and before PreShadow is filtered, as the game's own passes do, and they use their own camera,
/// environment and scene-material blocks and their own cascade sampler, so nothing the other passes read changes.
/// </remarks>
internal sealed class GamePreShading(StageServices services, DeferredScene scene, PassIdStamper stamper, CubeEnvironment cubeEnvironment, SkyBake skyBake,
    EntranceInterior interior)
    : IPreShadingOverride, IDisposable
{
    const string CharaPass = "preshading_chara", FieldPass = "preshading_field", LeafPass = "preshading_field_leaf", EntrancePass = "preshading_field_entrance",
        WaterPass = "preshading_field_water", LeafResolvePass = "field_leaf", EntranceResolvePass = "field_entrance", CharaCameraKey = "ctx_preshading",
        FieldCameraKey = "ctx_preshading_field",
        EnvironmentKey = "env_preshading", SceneMaterialKey = "scenemat_preshading", CharaSceneMaterialKey = "scenemat_preshading_chara",
        CharaResolvePrefix = "chara_";

    static readonly string[] CharacterCameraKeys = [.. Enumerable.Range(0, CharacterShadowFit.MostMaps).Select(i => $"{CharaCameraKey}_{i}")];

    // The field programs read their tiles' flags from a storage buffer at this binding.
    const uint TileFlagsBinding = 0;

    readonly GpuApi _gl = services.Gl;
    readonly PreShadingFramebuffer _charaFramebuffer = new(services.Gl, writesAmbient: false);
    readonly PreShadingFramebuffer _fieldFramebuffer = new(services.Gl, writesAmbient: true);
    readonly PreShadingTextures _textures = new(services.Gl);
    readonly FogExpandPass _fogExpand = new(services.Gl);
    readonly DilatePass _dilate = new(services.Gl);
    readonly ShadowFadePass _shadowFade = new(services.Gl);
    readonly CharacterFinishPass _characterFinish = new(services.Gl);
    readonly LocalLightMaskPass _localLightMask = new(services.Gl);
    readonly TileFlagsBuffer _tileFlags = new(services.Gl, TileFlagsBuffer.PreShadingWord);
    PreShadingPass? _chara, _field, _leaf, _entrance, _water;
    VolumeMaskPass? _volumeMask;
    VolumeRaymarchPass? _raymarch;
    bool _loaded, _volumeMaskLoaded;

    // The sky inputs the pre-shading last bound, for the forward programs whose own fog reads the same ones; null before the first frame.
    public ForwardSkyInputs? Sky { get; private set; }

    public unsafe void Run(FrameContext frame)
    {
        // Nothing wrote PreFog but this, so it is black wherever the game's passes do not draw.
        _gl.ClearTexImage(frame.Targets.PreFog.Handle, 0, PixelFormat.Rgba, PixelType.Float, null);
        _gl.ClearTexImage(frame.Targets.PreFogHalf.Handle, 0, PixelFormat.Rgba, PixelType.Float, null);

        if (frame.Shadow.Cascades is not { } cascades || !TryLoad()
            || services.Resources.Held(FrameUniformKeys.Environment) is not { } environment
            || services.Resources.Held(FrameUniformKeys.SceneMaterial) is not { } sceneMaterial)
            return;

        var resources = services.Resources;
        var targets = frame.Targets;
        var totk = frame.TotkEnvironment();
        var fog = PreShadingFog.From(totk, SkyStage.Intensity(frame), totk.Settings.SkyFogStrength);
        var (entranceSky, entranceGround) = totk.EntranceLight(frame.Setup.HemiSky, frame.Setup.HemiGround);
        var withFog = TotkPreShadingEnvironment.From(environment, EnvironmentKey, fog, entranceSky, entranceGround, totk.DungeonEntrance, targets.CascadeSize, frame.Camera.FovRadians);
        resources.Bind(withFog);

        // The passes read PreShadow's static-shadow channel, which is 1 where nothing is statically shadowed; the approximation leaves it 0, so they read a copy with it set.
        _gl.CopyImageSubData(targets.PreShadow.Handle, CopyImageSubDataTarget.Texture2D, 0, 0, 0, 0,
            targets.PreShadowScratch.Handle, CopyImageSubDataTarget.Texture2D, 0, 0, 0, 0, (uint)targets.PreShadow.Width, (uint)targets.PreShadow.Height, 1);
        FillStaticShadow(targets, targets.PreShadowScratch);
        uint volumeMask = totk.Settings.UseVolumeMaskEffect && VolumeMask() is { } mask ? mask.Run(resources, targets, frame.Setup).Handle : 0;
        if (volumeMask == 0)
            volumeMask = FlatVolumeMask(targets, fog.VolumeMask);
        _textures.Bind(targets, targets.PreShadowScratch, cubeEnvironment.Handle, skyBake.BakedInscatter, fog.VolumeMask, volumeMask, interior.Thickness);
        Sky = new ForwardSkyInputs(cubeEnvironment.Handle, skyBake.BakedInscatter, _textures.VolumeMaskHandle);

        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.CullFace);
        (_raymarch ??= new VolumeRaymarchPass(_gl)).Run(resources, frame, cascades);
        ClipOrigin.Game(_gl, true);

        var lit = TotkPreShadingSceneMaterial.From(sceneMaterial, SceneMaterialKey, frame.Setup.HemiSky, frame.Setup.HemiGround, frame.Settings.Shadows.FilterTexels);
        DrawChara(frame, cascades, TotkPreShadingSceneMaterial.ForCharacters(lit.Bytes, CharaSceneMaterialKey, frame.Settings.Shadows.FilterTexels));
        DrawField(frame, cascades, lit);
        DrawUntiled(frame, cascades, lit, _leaf, LeafResolvePass);
        // The hall seen through a shrine's doorway is under the ground, out of the world's fog, and only the entrance's own haze is over it.
        resources.Bind(TotkPreShadingEnvironment.From(environment, EnvironmentKey, PreShadingFog.Off(totk), entranceSky, entranceGround, totk.DungeonEntrance, targets.CascadeSize, frame.Camera.FovRadians));
        DrawUntiled(frame, cascades, lit, _entrance, EntranceResolvePass);
        resources.Bind(withFog);
        DrawUntiled(frame, cascades, lit, _water, DeferredScene.WaterPass);

        ClipOrigin.Game(_gl, false);

        _fogExpand.Run(resources, targets);
        _shadowFade.Run(resources, targets, frame.Camera.NearPlane, frame.Camera.FarPlane);
        _characterFinish.Run(resources, frame);
        // The game's preshading_filter then keeps the characters' toon edge term only where a local light falls.
        // TODO: KRS draws no local lights, so the light pre-pass is black and the mask zeroes every character; Light.CharacterLocalLightMask turns it off for scenes that are lit by them.
        if (frame.Settings.Light.CharacterLocalLightMask && CharacterPassIds() is { Count: > 0 } characterPasses)
            _localLightMask.Run(resources, targets, characterPasses, LightPrepassThreshold(sceneMaterial));
        _dilate.Run(resources, targets);
        _textures.Unbind();
        resources.BindCamera(FrameUniformKeys.SceneCamera);
        resources.BindEnvironment();
        resources.BindUbo(FrameUniformKeys.SceneMaterial, TotkBindings.SceneMaterial);
        _gl.ActiveTexture(TextureUnit.Texture0);
        GLDiagnostics.CheckPass(_gl, "game pre-shading");
    }

    public void Dispose()
    {
        _chara?.Dispose();
        _field?.Dispose();
        _leaf?.Dispose();
        _entrance?.Dispose();
        _water?.Dispose();
        _volumeMask?.Dispose();
        _raymarch?.Dispose();
        _textures.Dispose();
        _fogExpand.Dispose();
        _dilate.Dispose();
        _shadowFade.Dispose();
        _characterFinish.Dispose();
        _localLightMask.Dispose();
        _tileFlags.Dispose();
        _charaFramebuffer.Dispose();
        _fieldFramebuffer.Dispose();
    }

    // The character passes' pixels are the ones their shapes stamp: once on the cascades for those outside every character's box, and once inside each on its map.
    void DrawChara(FrameContext frame, ScreenSpaceShadowAndAoPass.CascadeParams cascades, Ubo sceneMaterial)
    {
        var passIds = CharacterPassIds();
        if (_chara is null || passIds.Count == 0)
            return;

        var resources = services.Resources;
        resources.Bind(PreShadingCascades.Camera(CharaCameraKey, frame, cascades, field: false));
        resources.Bind(sceneMaterial);
        _charaFramebuffer.Bind(frame.Targets);
        var maps = frame.Shadow.Characters ?? [];
        var mask = Mask(frame, passIds, claimsUnstamped: false);
        var boxes = maps.Count == 0 ? null : new CharacterBoxes(maps, -1, frame.Targets.LinearDepthHalf.Handle, frame.Setup.Cam.ViewInv,
            frame.Setup.Cam.TanHalf, frame.Camera.NearPlane, frame.Camera.FarPlane);
        _chara.Draw(resources, mask with { Boxes = boxes });
        if (boxes is null)
            return;

        for (int i = 0; i < maps.Count; i++)
        {
            resources.Bind(PreShadingCascades.Camera(CharacterCameraKeys[i], frame, maps[i].Cascades, field: false, single: true));
            _textures.BindCascades(maps[i].Cascades.Texture);
            _chara.Draw(resources, mask with { Boxes = boxes with { Only = i } });
        }
        _textures.BindCascades(frame.Targets.ShadowCascades.Handle);
    }

    // The pass IDs of the character resolves, which the character pre-shading pass serves.
    HashSet<int> CharacterPassIds() =>
        [.. scene.ResolvedPasses.Where(p => p.Name.StartsWith(CharaResolvePrefix, StringComparison.Ordinal)).Select(p => p.PassIndex + 1)];

    // The luminance a local light must pass for a character to keep its toon edge term, as the scene's block holds it.
    static float LightPrepassThreshold(ReadOnlyMemory<byte> sceneMaterial) =>
        BitConverter.ToSingle(sceneMaterial.Span[TotkSceneMaterialLayout.SceneShadingLightPrepassParam..]);

    // The field pass lights what the field and gloom resolve passes do: the pixels stamped with them, and the terrain, which no shape stamps.
    void DrawField(FrameContext frame, ScreenSpaceShadowAndAoPass.CascadeParams cascades, Ubo sceneMaterial)
    {
        int field = scene.PassIndex(DeferredScene.DefaultPass);
        HashSet<int> passIds = [.. scene.ResolvedPasses.Where(p => p.Name is DeferredScene.DefaultPass or DeferredScene.MiasmaPass).Select(p => p.PassIndex + 1)];
        if (_field is null || passIds.Count == 0)
            return;

        var resources = services.Resources;
        resources.Bind(PreShadingCascades.Camera(FieldCameraKey, frame, cascades, field: true));
        resources.Bind(sceneMaterial);
        _tileFlags.Reset();
        _gl.BindBufferBase(BufferTargetARB.ShaderStorageBuffer, TileFlagsBinding, _tileFlags.Handle);
        _fieldFramebuffer.Bind(frame.Targets);
        _field.Draw(resources, Mask(frame, passIds, claimsUnstamped: passIds.Contains(field + 1) && stamper.ClaimPass(frame) == field));
    }

    // The leaf, entrance and water passes light the same way from the same blocks, over the pixels their own resolve passes light, and draw as one quad.
    void DrawUntiled(FrameContext frame, ScreenSpaceShadowAndAoPass.CascadeParams cascades, Ubo sceneMaterial, PreShadingPass? pass, string resolvePass)
    {
        int index = scene.PassIndex(resolvePass);
        if (pass is null || index < 0 || scene.ResolvedPasses.All(p => p.PassIndex != index))
            return;

        var resources = services.Resources;
        resources.Bind(PreShadingCascades.Camera(CharaCameraKey, frame, cascades, field: false));
        resources.Bind(sceneMaterial);
        _fieldFramebuffer.Bind(frame.Targets);
        pass.Draw(resources, Mask(frame, new HashSet<int> { index + 1 }, claimsUnstamped: false));
    }

    static PreShadingMask Mask(FrameContext frame, IReadOnlySet<int> passIds, bool claimsUnstamped) =>
        new(frame.Targets.PassId.Handle, frame.Targets.LinearDepth.Handle, passIds, claimsUnstamped,
            new Vector2(frame.Targets.PreShadow.Width, frame.Targets.PreShadow.Height));

    // Sets the copy's y channel to 1 and leaves the rest.
    void FillStaticShadow(RenderTargets targets, GpuTexture copy)
    {
        targets.BindColorTarget(copy);
        _gl.ColorMask(false, true, false, false);
        _gl.ClearColor(0f, 1f, 0f, 0f);
        _gl.Clear(ClearBufferMask.ColorBufferBit);
        _gl.ColorMask(true, true, true, true);
    }

    // A mask with all its air sunlit and the given share of the screen covered, for the march to shade where no effect draws one.
    unsafe uint FlatVolumeMask(RenderTargets targets, float share)
    {
        float* texel = stackalloc float[] { 1f, share, share, 0f };
        _gl.ClearTexImage(targets.VolumeMask.Handle, 0, PixelFormat.Rgba, PixelType.Float, texel);
        return targets.VolumeMask.Handle;
    }

    // The game's volume-mask effect, or null when it was not prepared.
    VolumeMaskPass? VolumeMask()
    {
        if (!_volumeMaskLoaded)
        {
            _volumeMask = VolumeMaskPass.Create(_gl, services.Programs, services.Directories);
            _volumeMaskLoaded = true;
        }
        return _volumeMask;
    }

    bool TryLoad()
    {
        if (!_loaded)
        {
            _chara = PreShadingPass.Load(_gl, services.Programs, services.Directories, CharaPass);
            _field = PreShadingPass.Load(_gl, services.Programs, services.Directories, FieldPass);
            _leaf = PreShadingPass.Load(_gl, services.Programs, services.Directories, LeafPass);
            _entrance = PreShadingPass.Load(_gl, services.Programs, services.Directories, EntrancePass);
            _water = PreShadingPass.Load(_gl, services.Programs, services.Directories, WaterPass);
            _loaded = true;
        }
        return _chara is not null || _field is not null || _leaf is not null || _entrance is not null || _water is not null;
    }
}
