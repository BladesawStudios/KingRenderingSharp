using System.Numerics;

namespace KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

/// <summary>
/// A <c>game::wm::ResDemoPalette</c>: what one cutscene shot changes about the palette in effect. A value is null where the shot
/// leaves the palette's own.
/// </summary>
public sealed record DemoShot(
    string Name, float? FogDensity, float? FogStart, float? FogEnd, float? YFogDensity,
    float? SunAzimuthDegrees, float? SunElevationDegrees, float? CharacterSunScale, float? CharacterAmbientScale)
{
    internal static DemoShot From(string name, EnvPalette raw)
    {
        float? Gated(string flag, string key) => raw.GetBool(flag, false) && raw.TryGetFloat(key, out float value) ? value : null;
        return new DemoShot(name,
            Gated("IsFog", "FogDensity"), Gated("IsFogNear", "FogNear"), Gated("IsFogFar", "FogFar"), Gated("IsYFog", "YFogDensity"),
            Gated("IsDirectSunAzimuth", "DirectSunAzimuth"), Gated("IsDirectSunElevation", "DirectSunElevation"),
            Gated("IsCharMainLightScale", "CharMainLightScale"), Gated("IsCharAmbScale", "CharAmbScale"));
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
