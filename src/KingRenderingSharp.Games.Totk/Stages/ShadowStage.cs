using KingRenderingSharp.Content.Rendering.Settings;
using System.Numerics;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Graph.Debug;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Content.Graphics.Ubos;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Games.Totk.Deferred;
using KingRenderingSharp.Games.Totk.Deferred.PreShading;
using KingRenderingSharp.Games.Totk.Terrain;

namespace KingRenderingSharp.Games.Totk.Stages;

/// <summary>Draws the sun's shadow map, or its cascades.</summary>
internal sealed partial class ShadowStage(StageServices services, TerrainRenderer terrain, GBufferControlInputs control) : IFrameStage
{
    // The bias a cascade is given at least, in its own texels: the 0.0015 m an actor scene uses over its 0.00125 m texels.
    const float CascadeBiasTexels = 1.2f;

    // The constant part of the cascades' polygon offset, in the depth buffer's own units, which goes with the slope-scaled part the settings hold.
    const float ConstantOffset = 2f;

    // The slope-scaled offset a character's own map is drawn with: the game's is not known.
    const float CharacterSlopeOffset = 2f;

    // How many of a cascade's texels a mover's radius has to span to be drawn into it.
    const float SmallestMoverTexels = 2f;

    readonly ShadowPass _shadow = new(services.Gl);
    readonly CharacterShadowTargets _characterTargets = new(services.Gl);
    readonly CharacterShadowFit _characterFit = new();

    // How long a frame may spend finding which instances each shadow draws: a little in the view, and as long as it takes for a picture that is kept.
    const double ViewRunsMs = 3.0, ExactRunsMs = 3_600_000.0;

    GLResourceCache Resources => services.Resources;

    public void Run(FrameContext frame)
    {
        var request = frame.Request;
        var cache = frame.ShadowCache;
        // The casters draw with their depth programs, which read the same control texels the G-buffer pass binds; left to whatever the frame before bound, a
        // shrine's rock took its mode from that and cast a shadow of depth 0 over itself as the view turned.
        control.Bind();
        InstanceShadowRuns.BeginFrame(frame.Settings.Shadows.Exact ? ExactRunsMs : ViewRunsMs);

        if (request.ShadowFocus is { } shadowFocus)
            foreach (var batch in frame.Instances)
                batch.Shadow.Update(shadowFocus);

        var cascadeParams = request.ShadowCascades is { Count: > 0 } cascades && frame.ShadowMapOverride is null
            ? RenderCascades(frame, cascades)
            : null;

        var modelRowsPerActor = request.Actors.Select(a => a.ModelMatrixRows).ToArray();

        if (cascadeParams is not null)
        {
            var first = new ShadowFocus(request.ShadowCascades![0].Center, cache.CascadeRadius[0]);
            var characters = frame.Settings.Shadows.Characters ? RenderCharacters(frame, request.ShadowCascades![0].Center) : null;
            frame.Shadow = new ShadowResult(cache.CascadeLight[0], first.Min, first.Max, cascadeParams, characters);
        }
        else if (frame.ShadowMapOverride is null && CachedMapIsCurrent(frame, modelRowsPerActor))
        {
            frame.Shadow = new ShadowResult(cache.LightMatrices, cache.RotatedLo, cache.RotatedHi);
        }
        else
        {
            DrawShadowMap(frame, modelRowsPerActor);
        }
    }

    // True when nothing the last shadow map was drawn from has changed.
    static bool CachedMapIsCurrent(FrameContext frame, Vector4[][] modelRowsPerActor)
    {
        var request = frame.Request;
        var cache = frame.ShadowCache;
        return cache.ModelRowsPerActor is not null && cache.SunWorld == frame.Setup.SunWorld
            && ShadowSignatures.ActorRowsEqual(cache.ModelRowsPerActor, modelRowsPerActor)
            && ShadowSignatures.PosesEqual(cache.BonesPerActor, request.Actors)
            && cache.Focus == request.ShadowFocus
            && cache.InstanceSignature == ShadowSignatures.InstanceSignature(frame.Instances, request.ShadowFocus is not null);
    }

    void DrawShadowMap(FrameContext frame, Vector4[][] modelRowsPerActor)
    {
        var request = frame.Request;
        var cache = frame.ShadowCache;

        (Vector3 lo, Vector3 hi) = request.ShadowFocus is { } focus
            ? (focus.Min, focus.Max)
            : ShadowSignatures.CombinedBounds(request.Actors, frame.Instances);
        var light = ShadowPass.BuildLightMatrices(lo, hi, frame.Setup.SunWorld);
        frame.Shadow = new ShadowResult(light, lo, hi);

        if (frame.ShadowMapOverride is not null)
            return;

        Resources.Bind(services.Profile.Camera(FrameUniformKeys.LightCamera, frame.Setup.Cam.ForLight(light.View, light.Proj)));
        frame.Targets.BindShadowTarget();
        _shadow.Run(Resources, ShadowGroups(frame, request.ShadowFocus), services.Drawer);
        GLDiagnostics.CheckPass(services.Gl, "shadow pass");
        Resources.BindCamera(FrameUniformKeys.SceneCamera);

        cache.SunWorld = frame.Setup.SunWorld;
        cache.ModelRowsPerActor = modelRowsPerActor;
        cache.BonesPerActor = request.Actors.Select(a => (Matrix4x4[]?)a.BoneWorldMatrices?.Clone()).ToArray();
        cache.Focus = request.ShadowFocus;
        cache.InstanceSignature = ShadowSignatures.InstanceSignature(frame.Instances, request.ShadowFocus is not null);
        cache.RotatedLo = lo;
        cache.RotatedHi = hi;
        cache.LightMatrices = light;
    }

    // What the single shadow map draws. With a focus, batches cast from their own shadow runs, including a batch the camera
    // sees none of, instead of from what is on screen.
    List<ActorDrawGroup> ShadowGroups(FrameContext frame, ShadowFocus? focus)
    {
        if (focus is null)
            return [.. frame.Setup.CastingGroups.Select(WithoutSceneColorShapes)];

        var groups = ActorGroups(frame);
        foreach (var batch in frame.Instances.Where(b => b.Shadow.Visible.Count > 0))
            groups.Add(ActorDrawGroup.ForBatch(services.Profile, batch, CastingShapes(batch), shadowRuns: true));
        return groups;
    }

    // The placed actors' casters, without the shapes that read the scene colour.
    static List<ActorDrawGroup> ActorGroups(FrameContext frame) =>
        frame.Setup.CastingGroups.Where(g => g.Batch is null).Select(WithoutSceneColorShapes).ToList();

    static ActorDrawGroup WithoutSceneColorShapes(ActorDrawGroup group) =>
        group with { Shapes = group.Shapes.Where(s => !s.ReadsSceneColor).ToList() };

    static List<LoadedShape> CastingShapes(InstanceBatch batch) =>
        batch.Model.Shapes.Where(s => s.Enabled && s.CastsShadow && !s.LeftOutOfOrdinaryPasses && !s.ReadsSceneColor && (batch.IncludeBlended || (!s.Blend && !s.ForceForward))).ToList();
}
