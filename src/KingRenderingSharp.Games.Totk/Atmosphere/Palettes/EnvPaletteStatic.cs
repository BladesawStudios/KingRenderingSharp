using System.Numerics;
using KingRenderingSharp.Core.Logging;
using KingRenderingSharp.Core.Rom;

namespace KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

/// <summary>The values every environment palette shares, from <c>Pack/PrequelEnvPaletteStatic.pack.zs</c>, which the game writes over its scene files' each frame.</summary>
internal sealed record EnvPaletteStatic(
    float RayleighBaseHeight, float MieBaseHeight, float MieScatteringCoeff, float ScatterFogFar, float ScatterFogDensity, float YFogEnd,
    Vector4 BloomComposeColor, IReadOnlyList<Vector4?> BloomLevelColors)
{
    const string Pack = "Pack/PrequelEnvPaletteStatic.pack.zs";
    const string Entry = Pack + "//WorldMgr/PrequelEnvPaletteStatic/000.game__wm__PrequelEnvPaletteStatic.bgyml";

    // The values the game ships, which stand in when the pack is missing. A bloom level with no colour of its own takes the sun's.
    public static readonly EnvPaletteStatic Default = new(15f, 1f, 0.0018f, 30000f, 0.85f, 160f, Vector4.One, [new(1f, 1f, 1f, 0.5f), Vector4.One, null, null]);

    public static EnvPaletteStatic Load(IRomAccess? rom)
    {
        if (rom is null || !rom.Exists(Pack))
            return Default;
        try
        {
            return EnvPalette.FromByml(rom.ReadByml(Entry)) is Dictionary<string, object?> raw ? From(raw) : Default;
        }
        catch (Exception ex)
        {
            Log.Warning($"[EnvPaletteStatic] failed to read the palettes' shared values, using the game's shipped ones: {ex.Message}");
            return Default;
        }
    }

    internal static EnvPaletteStatic From(Dictionary<string, object?> raw)
    {
        var values = new EnvPalette("static", raw);
        var colours = raw.GetValueOrDefault("BloomLayerColor") as object?[] ?? [];
        var unused = raw.GetValueOrDefault("BloomLayerColorNoUse") as object?[] ?? [];
        return new EnvPaletteStatic(
            values.GetFloat("Rayleigh_baseHeigh", Default.RayleighBaseHeight), values.GetFloat("Mie_baseHeight", Default.MieBaseHeight),
            values.GetFloat("Mie_scatteringCoeff", Default.MieScatteringCoeff), values.GetFloat("SfParam_far", Default.ScatterFogFar),
            values.GetFloat("SfParam_density", Default.ScatterFogDensity), values.GetFloat("YFogEnd", Default.YFogEnd),
            values.GetColor("BloomComposeColor", Default.BloomComposeColor),
            [.. Enumerable.Range(0, Default.BloomLevelColors.Count).Select(Level)]);

        Vector4? Level(int i) =>
            i >= colours.Length ? Default.BloomLevelColors[i]
            : i < unused.Length && unused[i] is true ? null
            : new EnvPalette("level", new Dictionary<string, object?> { ["Color"] = colours[i] }).GetColor("Color", Vector4.One);
    }
}
