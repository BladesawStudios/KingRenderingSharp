using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Content.Graphics.Ubos;
using KingRenderingSharp.Graph.Debug;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Games.Totk.Deferred.PreShading;

namespace KingRenderingSharp.Games.Totk.Stages;

/// <summary>The shadow maps characters have to themselves.</summary>
internal sealed partial class ShadowStage : IDisposable
{
    public void Dispose() => _characterTargets.Dispose();

    // Each chosen character's map, holding what casts into it, seen from the sun and framed on the character.
    List<CharacterShadowMap> RenderCharacters(FrameContext frame, Vector3 firstCentre)
    {
        var settings = frame.TotkEnvironment().Settings;
        var actors = frame.Request.Actors;
        var scene = CharacterShadowFit.Characters(actors);
        _characterFit.Forget(scene);
        int slots = CharacterShadowFit.Slots(scene, settings.AutomaticCharacterShadowMaps);
        int size = CharacterShadowTargets.SizeFor(slots, Math.Clamp(settings.CharacterShadowResolution, MinCascadeSize, MaxCascadeSize));
        _characterTargets.Reserve(slots, size);

        var camera = frame.Setup.Cam;
        var first = new ShadowFocus(firstCentre, frame.ShadowCache.CascadeRadius[0]);
        var characters = _characterFit.Select(scene, camera.ViewProj, camera.ViewInv.Translation, first, settings.AutomaticCharacterShadowMaps);
        var maps = new List<CharacterShadowMap>(characters.Count);
        if (characters.Count == 0)
            return maps;

        var groups = ActorGroups(frame);
        var bounds = actors.Select(ShadowSignatures.ActorBounds).ToArray();
        var batches = frame.Instances.Where(b => b.Shadow.Cascade(0).Count > 0)
            .Select(b => ActorDrawGroup.ForBatch(services.Profile, b, CastingShapes(b), shadowRuns: true, cascade: 0))
            .ToList();

        foreach (var character in characters)
        {
            var (light, half, depth) = _characterFit.Fit(character, frame.Setup.SunWorld);
            uint texture = _characterTargets.Bind(maps.Count);
            var centre = Vector3.Transform(character.Root, light.View);
            float farthest = Farthest(character, light.View);
            var casters = groups.Where((_, i) => Overlaps(bounds[i], light.View, centre, half, farthest)).Concat(batches).ToList();
            DrawCharacter(frame, character, light, casters);

            float texel = 2f * half / size;
            float bias = MathF.Max(frame.Request.ShadowBias, CascadeBiasTexels * texel) / depth;
            var cascades = new ScreenSpaceShadowAndAoPass.CascadeParams(texture, [light.ViewProj, light.ViewProj, light.ViewProj, light.ViewProj],
                [texel, texel, texel, texel], [bias, bias, bias, bias], [1f / depth, 1f / depth, 1f / depth, 1f / depth], size);
            var (lo, hi) = CharacterShadowFit.Served(character);
            maps.Add(new CharacterShadowMap(lo, hi, cascades));
        }

        GLDiagnostics.CheckPass(services.Gl, "character shadows");
        Resources.BindCamera(FrameUniformKeys.SceneCamera);
        return maps;
    }

    static float Farthest(CharacterShadowFit.Character character, Matrix4x4 view) =>
        Enumerable.Range(0, 8).Min(i => Vector3.Transform(CharacterShadowFit.Corner(character.Lo, character.Hi, i), view).Z);

    // Whether a box, seen from the sun, comes within reach of a map's centre either way and is not wholly behind what the map serves.
    static bool Overlaps((Vector3 Lo, Vector3 Hi) box, Matrix4x4 view, Vector3 centre, float reach, float farthest)
    {
        var lo = new Vector2(float.MaxValue);
        var hi = new Vector2(float.MinValue);
        float nearest = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(CharacterShadowFit.Corner(box.Lo, box.Hi, i), view);
            lo = Vector2.Min(lo, new Vector2(p.X, p.Y));
            hi = Vector2.Max(hi, new Vector2(p.X, p.Y));
            nearest = MathF.Max(nearest, p.Z);
        }
        return nearest >= farthest && lo.X <= centre.X + reach && hi.X >= centre.X - reach && lo.Y <= centre.Y + reach && hi.Y >= centre.Y - reach;
    }

    void DrawCharacter(FrameContext frame, CharacterShadowFit.Character character, ShadowPass.LightMatrices light, List<ActorDrawGroup> casters)
    {
        Resources.Bind(services.Profile.Camera(FrameUniformKeys.LightCamera, frame.Setup.Cam.ForLight(light.View, light.Proj)));
        var gl = services.Gl;
        gl.Enable(EnableCap.DepthClamp);
        float slope = frame.TotkEnvironment().Settings.ShadowSlopeOffset;
        gl.Enable(EnableCap.PolygonOffsetFill);
        gl.PolygonOffset(slope, slope > 0f ? ConstantOffset : 0f);
        _shadow.Run(Resources, casters, services.Drawer);

        if (frame.TotkEnvironment().Terrain is { } host && terrain.Available)
        {
            var (lo, hi) = (character.Lo, character.Hi);
            var focus = new ShadowFocus((lo + hi) * 0.5f, (hi - lo).Length() * 0.5f);
            terrain.DrawShadow(host, 0, frame.Camera, focus, light, frame.Setup.Cam);
        }
        gl.Disable(EnableCap.PolygonOffsetFill);
        gl.Disable(EnableCap.DepthClamp);
    }
}
