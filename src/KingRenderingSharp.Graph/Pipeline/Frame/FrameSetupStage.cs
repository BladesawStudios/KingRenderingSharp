using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Content.Graphics.Contracts;
using KingRenderingSharp.Content.Graphics.Data;
using KingRenderingSharp.Content.Graphics.Ubos;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Graph.Pipeline.Frame;

/// <summary>Derives the camera, sun and draw groups for the frame and uploads the uniforms every pass shares.</summary>
internal sealed class FrameSetupStage(StageServices services) : IFrameStage
{
    readonly ActorBlockCache _blocks = new(services.Profile);

    public void Run(FrameContext frame)
    {
        var profile = services.Profile;
        var lighting = frame.Settings;
        services.Drawer.DefaultBake.Strength = lighting.Light.DefaultBakeStrength;
        var environment = frame.Environment.ResolveLighting(lighting);

        var cam = CameraData.From(frame.Camera, frame.Targets.Width, frame.Targets.Height);
        if (lighting.Camera.EdgeFovDegrees > 0f)
            cam = cam with { StatedFovRadians = MathF.Min(float.DegreesToRadians(lighting.Camera.EdgeFovDegrees), frame.Camera.FovRadians) };
        var flipped = cam.FlippedY();
        var sunWorld = SunDirection.FromElevationAzimuth(lighting.Light.SunElevation, lighting.Light.SunAzimuth);
        var sunView = SunDirection.ToView(sunWorld, cam.View);
        bool gameOrigin = ClipOrigin.Supported(services.Gl);

        var (casting, groups, opaque) = BuildGroups(frame);
        frame.Setup = new FrameSetup(cam, flipped, gameOrigin, sunWorld, sunView,
            environment.SunColor, environment.HemiSky, environment.HemiGround, casting, groups, opaque,
            environment.HemiGround);

        services.Resources.Bind(profile.Camera(FrameUniformKeys.SceneCamera, cam));
        services.Resources.Bind(profile.Camera(FrameUniformKeys.GBufferCamera, gameOrigin ? cam : flipped));
        services.Resources.Bind(profile.Lighting(BuildSceneLighting(frame.Setup, frame.Settings, environment, frame.Targets.Height)));
    }

    // The game's own ratio (ModelSceneExtension::calcParticle_, p_dynamic_resolution_ratio): the view's height over 900 once it is taller than that, else 1. The resolve programs
    // multiply the pixel offsets of their toon edge by it, so the edge keeps its share of the picture as the picture grows.
    const float ReferenceHeight = 900f;

    internal static SceneLightingData BuildSceneLighting(FrameSetup setup, CommonSettings settings, EnvironmentLighting environment, int renderHeight) =>
        new(setup.SunView, setup.SunWorld, environment.SunColor, environment.HemiSky, environment.HemiGround,
            environment.VolumeMaskColor, environment.VolumeMaskIntensity, RenderTargets.ShadowMapSize,
            settings.Light.MidScale, settings.Light.HighlightScale, environment.EntranceSky, environment.EntranceGround,
            renderHeight > ReferenceHeight ? renderHeight / ReferenceHeight : 1f,
            environment.CharacterSunScale, environment.DynamicExposure);

    // Each actor gets its own group, with uniforms built fresh from its placement and pose, and its shapes filtered fresh so
    // toggling a shape takes effect on the next frame.
    (List<ActorDrawGroup> Casting, List<ActorDrawGroup> Groups, List<ActorDrawGroup> Opaque) BuildGroups(FrameContext frame)
    {
        var profile = services.Profile;

        _blocks.Trim(frame.Request.Actors.Count);
        var casting = frame.Request.Actors.Select((a, i) => ActorDrawGroup.ForActor(_blocks, a, i,
            a.Model.Shapes.Where(s => s.Enabled && !s.LeftOutOfOrdinaryPasses && (!s.Hidden || s.CastsShadow)).ToList())).ToList();

        foreach (var batch in frame.Instances.Where(b => b.Visible.Count > 0))
            casting.Add(ActorDrawGroup.ForBatch(profile, batch,
                batch.Model.Shapes.Where(s => s.Enabled && !s.LeftOutOfOrdinaryPasses && (!s.Hidden || s.CastsShadow) && (batch.IncludeBlended || (!s.Blend && !s.ForceForward))).ToList()));

        List<ActorDrawGroup> groups = [.. casting.Select(g => g with { Shapes = g.Shapes.Where(s => !s.Hidden).ToList() })];
        var opaque = groups
            .Select(g => g with { Shapes = g.Shapes.Where(s => !s.Blend && !s.ReadsSceneColor).ToList() })
            .Where(g => g.Shapes.Count > 0).ToList();
        return (casting, groups, opaque);
    }
}
