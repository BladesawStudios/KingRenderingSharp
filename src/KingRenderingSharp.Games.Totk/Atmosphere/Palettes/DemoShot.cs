using System.Numerics;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

/// <summary>
/// A <c>game::wm::ResDemoPalette</c>: what one cutscene shot changes about the palette in effect. A value is null where the shot
/// leaves the palette's own.
/// </summary>
public sealed record DemoShot(
    string Name, float? FogDensity, float? FogStart, float? FogEnd, float? YFogDensity,
    float? SunAzimuthDegrees, float? SunElevationDegrees, float? SunElevationFloorDegrees, Vector3? CharacterSunScale, Vector3? CharacterAmbientScale)
{
    internal static DemoShot From(string name, EnvPalette raw)
    {
        float? Gated(string flag, string key) => raw.GetBool(flag, false) && raw.TryGetFloat(key, out float value) ? value : null;
        return new DemoShot(name,
            Gated("IsFog", "FogDensity"), Gated("IsFogNear", "FogNear"), Gated("IsFogFar", "FogFar"), Gated("IsYFog", "YFogDensity"),
            Gated("IsDirectSunAzimuth", "DirectSunAzimuth"), Gated("IsDirectSunElevation", "DirectSunElevation"),
            Gated("IsDirectSunElevationClamp", "DirectSunElevationClamp"),
            CharacterScale(raw, "CharMainLightScale"), CharacterScale(raw, "CharAmbScale"));
    }

    // The scale as a colour: one value for all three channels, or multiplied per channel where the shot says so.
    static Vector3? CharacterScale(EnvPalette raw, string key)
    {
        if (!raw.GetBool("Is" + key, false))
            return null;
        var scale = new Vector3(raw.GetFloat(key, 1f));
        if (raw.GetBool($"Is{key}RGB", false))
            scale *= new Vector3(
                raw.GetFloat(key + "R", 1f), raw.GetFloat(key + "G", 1f), raw.GetFloat(key + "B", 1f));
        return scale;
    }

    // Aims the host's sun as the shot does. The game turns its azimuth from +Z toward +X, a quarter turn from the renderer's, and
    // keeps the sun at least as high as the floor.
    public void ApplySun(CommonSettings settings)
    {
        const float Radians = MathF.PI / 180f;
        if (SunAzimuthDegrees is { } azimuth)
            settings.Light.SunAzimuth = (azimuth - 90f) * Radians;
        if (SunElevationDegrees is { } elevation)
            settings.Light.SunElevation = elevation * Radians;
        if (SunElevationFloorDegrees is { } floor)
            settings.Light.SunElevation = MathF.Max(settings.Light.SunElevation, floor * Radians);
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
