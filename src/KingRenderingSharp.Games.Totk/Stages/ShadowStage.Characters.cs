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
        // Each shape's own box, so a neighbour only draws the pieces that can reach a character.
        var bounds = groups.Select((g, i) => g.Shapes.Select(s => ShadowSignatures.ShapeBounds(actors[i], s)).ToArray()).ToArray();
        var whole = bounds.Select(Union).ToArray();
        var batches = frame.Instances.Where(b => b.Shadow.Cascade(0).Count > 0)
            .Select(b => ActorDrawGroup.ForBatch(services.Profile, b, CastingShapes(b), shadowRuns: true, cascade: 0))
            .ToList();

        foreach (var character in characters)
        {
            var (light, half, depth) = _characterFit.Fit(character, frame.Setup.SunWorld);
            uint texture = _characterTargets.Bind(maps.Count);
            var (lo, hi) = CharacterShadowFit.Served(character);
            var served = SeenFromSun((lo, hi), light.View);
            var casters = new List<ActorDrawGroup>(batches);
            for (int i = 0; i < groups.Count; i++)
            {
                if (!CanShadow(SeenFromSun(whole[i], light.View), served))
                    continue;
                var reaching = groups[i].Shapes.Where((_, s) => CanShadow(SeenFromSun(bounds[i][s], light.View), served)).ToList();
                if (reaching.Count > 0)
                    casters.Add(groups[i] with { Shapes = reaching });
            }
            DrawCharacter(frame, character, light, casters);

            float texel = 2f * half / size;
            float bias = MathF.Max(frame.Request.ShadowBias, CascadeBiasTexels * texel) / depth;
            var cascades = new ScreenSpaceShadowAndAoPass.CascadeParams(texture, [light.ViewProj, light.ViewProj, light.ViewProj, light.ViewProj],
                [texel, texel, texel, texel], [bias, bias, bias, bias], [1f / depth, 1f / depth, 1f / depth, 1f / depth], size);
            maps.Add(new CharacterShadowMap(lo, hi, cascades));
        }

        GLDiagnostics.CheckPass(services.Gl, "character shadows");
        Resources.BindCamera(FrameUniformKeys.SceneCamera);
        return maps;
    }

    static (Vector3 Lo, Vector3 Hi) Union((Vector3 Lo, Vector3 Hi)[] boxes)
    {
        var (lo, hi) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (var box in boxes)
            (lo, hi) = (Vector3.Min(lo, box.Lo), Vector3.Max(hi, box.Hi));
        return (lo, hi);
    }

    // The box round a box as the sun sees it, nearer the sun being greater along z.
    static (Vector3 Lo, Vector3 Hi) SeenFromSun((Vector3 Lo, Vector3 Hi) box, Matrix4x4 view)
    {
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(CharacterShadowFit.Corner(box.Lo, box.Hi, i), view);
            lo = Vector3.Min(lo, p);
            hi = Vector3.Max(hi, p);
        }
        return (lo, hi);
    }

    // A caster shadows something in the box a map serves only if the two overlap as the sun sees them and the caster is not wholly behind.
    static bool CanShadow((Vector3 Lo, Vector3 Hi) caster, (Vector3 Lo, Vector3 Hi) served) =>
        caster.Hi.Z >= served.Lo.Z && caster.Lo.X <= served.Hi.X && caster.Hi.X >= served.Lo.X && caster.Lo.Y <= served.Hi.Y && caster.Hi.Y >= served.Lo.Y;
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
