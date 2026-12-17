using System.Numerics;
using KingRenderingSharp.Content.Rendering.Lighting;

namespace KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

/// <summary>
/// A <c>game::wm::ResDemoPalette</c>: what one cutscene shot changes about the palette in effect. A value is null where the shot
/// leaves the palette's own.
/// </summary>
public sealed record DemoShot(
    string Name, float? FogDensity, float? FogStart, float? FogEnd, float? YFogDensity,
    float? SunAzimuthDegrees, float? SunElevationDegrees, float? SunElevationFloorDegrees, Vector3? CharacterSunScale, float? CharacterAmbientScale)
{
    internal static DemoShot From(string name, EnvPalette raw)
    {
        float? Gated(string flag, string key) => raw.GetBool(flag, false) && raw.TryGetFloat(key, out float value) ? value : null;
        return new DemoShot(name,
            Gated("IsFog", "FogDensity"), Gated("IsFogNear", "FogNear"), Gated("IsFogFar", "FogFar"), Gated("IsYFog", "YFogDensity"),
            Gated("IsDirectSunAzimuth", "DirectSunAzimuth"), Gated("IsDirectSunElevation", "DirectSunElevation"),
            Gated("IsDirectSunElevationClamp", "DirectSunElevationClamp"),
            SunScale(raw), Gated("IsCharAmbScale", "CharAmbScale"));
    }

    // The scale as a colour: one value for all three channels, or multiplied per channel where the shot says so.
    static Vector3? SunScale(EnvPalette raw)
    {
        if (!raw.GetBool("IsCharMainLightScale", false))
            return null;
        var scale = new Vector3(raw.GetFloat("CharMainLightScale", 1f));
        if (raw.GetBool("IsCharMainLightScaleRGB", false))
            scale *= new Vector3(
                raw.GetFloat("CharMainLightScaleR", 1f), raw.GetFloat("CharMainLightScaleG", 1f), raw.GetFloat("CharMainLightScaleB", 1f));
        return scale;
    }

    // Aims the host's sun as the shot does. The game turns its azimuth from +Z toward +X, a quarter turn from the renderer's, and
    // keeps the sun at least as high as the floor.
    public void ApplySun(LightingContext lighting)
    {
        const float Radians = MathF.PI / 180f;
        if (SunAzimuthDegrees is { } azimuth)
            lighting.SunAzimuth = (azimuth - 90f) * Radians;
        if (SunElevationDegrees is { } elevation)
            lighting.SunElevation = elevation * Radians;
        if (SunElevationFloorDegrees is { } floor)
            lighting.SunElevation = MathF.Max(lighting.SunElevation, floor * Radians);
    }

    // The palette with this shot's fog in place of its own.
    public EnvPalette ApplyFog(EnvPalette palette)
    {
        var overrides = new Dictionary<string, object?>();
        if (FogDensity is { } density)
            overrides["FogColor"] = WithAlpha(palette.FogColor, density);
        if (FogStart is { } start)
            overrides["FogStart"] = (double)start;
        if (FogEnd is { } end)
            overrides["FogEnd"] = (double)end;
        if (YFogDensity is { } height)
            overrides["YFogColor"] = WithAlpha(palette.YFogColor, height);
        return overrides.Count == 0 ? palette : palette.With(overrides);
    }

    static object?[] WithAlpha(Vector3 color, float alpha) => [(double)color.X, (double)color.Y, (double)color.Z, (double)alpha];
}
