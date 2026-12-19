using System.Numerics;
using KingRenderingSharp.Content.Graphics.Contracts;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Games.Botw;

/// <summary>BotW's per-frame environment. Fixed daylight until the game's own sky and weather data are read.</summary>
internal sealed class BotwEnvironment(BotwEnvironmentSettings settings) : IFrameEnvironment
{
    public BotwEnvironmentSettings Settings { get; } = settings;

    public Vector3 SunColor { get; set; } = new(1.6f, 1.5f, 1.35f);
    public Vector3 HemiSky { get; set; } = new(0.55f, 0.65f, 0.85f);
    public Vector3 HemiGround { get; set; } = new(0.25f, 0.22f, 0.18f);
    public Vector3 Background { get; set; } = new(0.35f, 0.5f, 0.75f);


    public EnvironmentLighting ResolveLighting(CommonSettings settings) =>
        new(SunColor, HemiSky * settings.Light.AmbientScale, HemiGround * settings.Light.AmbientScale, Vector3.Zero, 0f);

    public PresentGrade PresentGrade => PresentGrade.Neutral;
}
