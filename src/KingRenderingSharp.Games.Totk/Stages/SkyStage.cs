using KingRenderingSharp.Content.Graphics;
﻿using KingRenderingSharp.Content.Assets;
using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Games.Totk.Atmosphere;
using KingRenderingSharp.Games.Totk.Atmosphere.Clouds;
using KingRenderingSharp.Games.Totk.Sky;
using KingRenderingSharp.Games.Totk.Sky.Clouds;
using KingRenderingSharp.Games.Totk.Sky.PostFx;
using KingRenderingSharp.Games.Totk.Sky.Precompute;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Games.Totk.Stages;

/// <summary>
/// Paints the background into the HDR image before the resolve, which only writes pixels its pass-ID mask claims: the plain
/// background, then the game's sky shader over it, the sun and moon sprites, and the cloud dome.
/// </summary>
internal sealed class SkyStage(StageServices services, SkyBake bake) : IFrameStage, IDisposable
{
    readonly BackgroundPass _background = new(services.Gl);
    readonly SkyPostFxPass _skyPostFx = new(services.Gl, services.Programs);
    readonly GroundPass _ground = new(services.Gl);
    readonly SkyBodyPass _skyBody = new(services.Gl, services.Directories.SystemTextures);
    readonly CloudDomePass _cloudDome = new(services.Gl, services.Programs, services.Directories.SystemTextures);

    public void Run(FrameContext frame)
    {
        var lighting = frame.Settings;
        var environment = frame.TotkEnvironment();
        var settings = environment.Settings;

        _background.Run(services.Resources, frame.Targets, lighting.Light.Background, lighting.Light.BackgroundColor,
            new BackgroundPass.Inputs(environment.Palette, frame.Setup.SunWorld, frame.Setup.Cam.ViewInv, frame.Setup.Cam.TanHalf,
                environment.SkyPostFx, environment.CloudPostFx, settings.AtmosphereIntensity));
        GLDiagnostics.CheckPass(services.Gl, "background");

        if (lighting.Light.Background != BackgroundMode.Sky)
            return;

        if (settings.UseRealSkyShader && _skyPostFx.Available)
        {
            DrawSky(frame);
            DrawGround(frame);
        }
        if (settings.ShowSun || settings.ShowMoon)
            DrawBodies(frame);
        if (settings.UseRealCloudDome)
            DrawClouds(frame);
    }

    // The brightness the sky and the fog that fades the scene into it share. The baked table holds the sky as bright as the game draws it.
    internal static float Intensity(FrameContext frame) => frame.TotkEnvironment().Settings.AtmosphereIntensity;

    internal static SkyPostFxPass.Look SkyLook(FrameContext frame)
    {
        var environment = frame.TotkEnvironment();
        var settings = environment.Settings;
        var palette = environment.Palette;

        float intensity = Intensity(frame);
        Vector3 hazeColor = palette.FogColor * intensity;
        var fog = settings.UseSkyFog
            ? SkyPostFxPass.Resolve(palette, intensity, settings.SkyFogStrength)
            : default;
        return new SkyPostFxPass.Look(environment.SkyPostFx, intensity, hazeColor, settings.SkyHorizonHaze, fog);
    }

    // The game draws terrain below the horizon. With none, the view there shows the ground as the ambient light from below sees it, already lit by the sun.
    internal static Vector3 GroundColour(FrameContext frame) => frame.Setup.SkyGround;

    void DrawSky(FrameContext frame)
    {
        frame.Targets.BindColorTarget(frame.Targets.Final);
        _skyPostFx.Run(services.Resources, bake.BakedInscatter, SkyView.From(frame.Setup.Cam), frame.Setup.SunWorld, SkyLook(frame));
        GLDiagnostics.CheckPass(services.Gl, "real sky postfx");
    }

    void DrawGround(FrameContext frame)
    {
        frame.Targets.BindColorTarget(frame.Targets.Final);
        _ground.Run(services.Resources, SkyView.From(frame.Setup.Cam), GroundColour(frame));
        GLDiagnostics.CheckPass(services.Gl, "sky ground");
    }

    void DrawBodies(FrameContext frame)
    {
        var lighting = frame.Settings;
        var environment = frame.TotkEnvironment();
        var settings = environment.Settings;
        var palette = environment.Palette;
        var cam = frame.Setup.Cam;

        // The disc is the sun seen through the atmosphere, reddening as it nears the horizon. Relative to the sun overhead, whose colour is the
        // palette's own SkySunColor, so a high sun is not tinted by an atmosphere it has barely crossed.
        float rayleighAmplifier = MathF.Max(0.02f, palette.SkyRayleighAmplifier);
        float mieAmplifier = palette.SkyMieAmplifier > 0f ? palette.SkyMieAmplifier : 1f;
        Vector3 sunHue = SunTransmittance.Colour(environment.SkyPostFx, rayleighAmplifier, mieAmplifier, lighting.Light.SunElevation)
            / Vector3.Max(SunTransmittance.Colour(environment.SkyPostFx, rayleighAmplifier, mieAmplifier, MathF.PI / 2f), new Vector3(1e-4f));
        float sunPeak = MathF.Max(sunHue.X, MathF.Max(sunHue.Y, sunHue.Z));
        if (sunPeak > 1e-6f) sunHue /= sunPeak;
        _skyBody.Run(services.Resources, frame.Targets, frame.Targets.Final, SkyView.From(cam),
            new SkyBodyPass.Params(
                SunDir: frame.Setup.SunWorld,
                MoonDir: SunDirection.FromElevationAzimuth(settings.MoonElevation, settings.MoonAzimuth),
                SunColor: sunHue * settings.SunSpriteIntensity,
                MoonColor: Vector3.One * settings.MoonSpriteIntensity,
                SunAngularRadius: float.DegreesToRadians(settings.SunAngularRadiusDegrees),
                MoonAngularRadius: float.DegreesToRadians(settings.MoonAngularRadiusDegrees),
                MoonPhase: settings.MoonPhase,
                DrawSun: settings.ShowSun,
                DrawMoon: settings.ShowMoon));
        GLDiagnostics.CheckPass(services.Gl, "sky bodies");
    }

    void DrawClouds(FrameContext frame)
    {
        var lighting = frame.Settings;
        var environment = frame.TotkEnvironment();
        var settings = environment.Settings;
        var palette = environment.Palette;
        var cam = frame.Setup.Cam;

        float seconds = _cloudDome.Advance(settings.AnimateClouds, settings.CloudSeconds);
        var layers = ResolveCloudLayers(environment, seconds, frame.Camera.Eye.Y);

        _cloudDome.Run(services.Resources, frame.Targets, layers,
            new CloudDomePass.Frame(palette, environment.CloudPostFx.Shared, seconds, cam, frame.Camera.Eye, frame.Setup.SunWorld,
                settings.CloudBrightness, lighting.Camera.Exposure, settings.CloudFade, palette.FogColor, lighting.Performance.CloudResolutionScale, bake.BakedInscatter));
        GLDiagnostics.CheckPass(services.Gl, "cloud dome");
    }

    // The layers the weather leaves visible, far to near. Without the weather's data only the first layer's baseline is drawn.
    static List<CloudDomePass.Layer> ResolveCloudLayers(TotkEnvironment environment, float seconds, float altitude)
    {
        var settings = environment.Settings;
        var weather = environment.CloudWeather;
        var palette = environment.Palette;
        var baseline = environment.CloudPostFx.Layers;
        int set = Math.Clamp(settings.CloudWeatherSet, 0, CloudWeather.WeatherCount - 1);

        var resolved = new List<(int Index, CloudPostFxLayer Layer)>();
        for (int i = 0; i < CloudWeather.LayerCount; i++)
        {
            if (!settings.IsCloudLayerEnabled(i))
                continue;
            var layer = weather == CloudWeather.Empty
                ? (i == 0 ? baseline[0] : null)
                : CloudLayerResolver.Resolve(baseline[i], weather.Motion[i],
                    i < CloudWeather.LookLayerCount ? weather.Looks[set, i] : null, settings.CloudWind, seconds, altitude);
            if (layer is not null)
                resolved.Add((i, layer));
        }

        // The palette authors two colour sets: the first layer's, and the one the others share.
        var colours = new[] { palette.Cloud0, palette.Cloud1 };
        return resolved
            .OrderByDescending(r => r.Layer.SkyHeight)
            .Select(r =>
            {
                int own = Math.Min(r.Index, 1);
                return new CloudDomePass.Layer(r.Layer,
                    colours[own].Present ? colours[own] : colours[own ^ 1].Present ? colours[own ^ 1] : CloudDomePass.FallbackCloudLayer(r.Layer));
            })
            .ToList();
    }

    public void Dispose()
    {
        _background.Dispose();
        _skyPostFx.Dispose();
        _ground.Dispose();
        _skyBody.Dispose();
        _cloudDome.Dispose();
    }
}
