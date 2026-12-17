using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Games.Totk.Atmosphere.Palettes;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Games.Totk.Deferred.Resolve;
using KingRenderingSharp.Games.Totk.Sky;
using KingRenderingSharp.Games.Totk.Sky.PostFx;
using KingRenderingSharp.Games.Totk.Sky.Precompute;
using KingRenderingSharp.Content.Rendering.Lighting;

namespace KingRenderingSharp.Games.Totk.Stages;

/// <summary>
/// Fills the environment cube before anything is lit by it, with the game's sky shader where a sky is drawn, and reads from it the
/// light colours particles use.
/// </summary>
internal sealed class EnvironmentCubeStage(StageServices services, SkyBake bake, CubeEnvironment cube, ForwardNeutralInputs inputs)
    : IFrameStage, IDisposable
{
    readonly SkyPostFxPass _sky = new(services.Gl, services.Programs);
    readonly GroundPass _ground = new(services.Gl);
    (SkyPostFxPass.Look, Vector3, Vector3, uint)? _drawn;

    public void Run(FrameContext frame)
    {
        var environment = frame.TotkEnvironment();
        bool sky = frame.Lighting.Background == BackgroundMode.Sky && environment.Settings.UseRealSkyShader && _sky.Available
            && bake.BakedInscatter != 0
            && environment.Settings.PaletteName != EnvPaletteLibrary.StudioLightPaletteName;
        if (!sky)
        {
            cube.Set(frame.Setup.HemiSky, frame.Setup.SkyGround);
            inputs.SkyLight = null;
            _drawn = null;
            return;
        }

        var key = (SkyStage.SkyLook(frame), SkyStage.GroundColour(frame), frame.Setup.SunWorld, bake.BakedInscatter);
        if (_drawn != key)
        {
            var (look, ground, sun, inscatter) = key;
            cube.Draw(frame.Camera.Eye, view =>
            {
                _sky.Run(services.Resources, inscatter, view, sun, look);
                _ground.Run(services.Resources, view, ground);
            });
            GLDiagnostics.CheckPass(services.Gl, "environment cube");
            _drawn = key;
        }

        var back = frame.Setup.Cam.ViewInv;
        var light = SkyLightAnalysis.Analyze(cube.Sample, new Vector3(back.M31, back.M32, back.M33), environment.CharacterAmbientTint);
        inputs.SkyLight = light;
        // Colours a palette authors itself stand.
        if (!environment.Palette.HasHemiColors)
            UseAmbient(frame, light);
    }

    // The frame is lit from the sky as the game's characters are, so the uniforms the setup stage uploaded are written again.
    void UseAmbient(FrameContext frame, in SceneSkyLight light)
    {
        var environment = frame.TotkEnvironment();
        float scale = frame.Lighting.AmbientScale * environment.Palette.AmbientScale;
        Vector3 sky = light.AmbientSky * scale, ground = light.AmbientGround * scale;
        frame.Setup = frame.Setup with { HemiSky = sky, HemiGround = ground };

        var (entranceSky, entranceGround) = environment.EntranceLight(sky, ground);
        var lighting = environment.ResolveLighting(frame.Lighting) with
        {
            HemiSky = sky, HemiGround = ground, EntranceSky = entranceSky, EntranceGround = entranceGround,
        };
        services.Resources.Bind(services.Profile.Lighting(FrameSetupStage.BuildSceneLighting(frame.Setup, frame.Lighting, lighting, frame.Targets.Height)));
    }

    public void Dispose()
    {
        _sky.Dispose();
        _ground.Dispose();
    }
}
