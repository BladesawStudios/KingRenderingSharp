using System.Numerics;
using KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

namespace KingRenderingSharp.Games.Totk.Tests;

public class EnvPaletteStaticTests
{
    static Dictionary<string, object?> Colour(double r, double g, double b, double a) => new() { ["R"] = r, ["G"] = g, ["B"] = b, ["A"] = a };

    [Fact]
    public void ALevelMarkedUnusedTakesNoColourOfItsOwn()
    {
        var shared = EnvPaletteStatic.From(new()
        {
            ["BloomLayerColor"] = new object?[] { Colour(1, 1, 1, 0.5), Colour(1, 1, 1, 1), Colour(1, 1, 1, 1), Colour(1, 1, 1, 0) },
            ["BloomLayerColorNoUse"] = new object?[] { false, false, true, true },
            ["Mie_baseHeight"] = 1.0,
        });

        Assert.Equal([new Vector4(1f, 1f, 1f, 0.5f), Vector4.One, null, null], shared.BloomLevelColors);
        Assert.Equal(1f, shared.MieBaseHeight);
        Assert.Equal(EnvPaletteStatic.Default.RayleighBaseHeight, shared.RayleighBaseHeight);
    }

    [Fact]
    public void TheSharedValuesReplaceTheSceneFilesAtmosphere()
    {
        var sky = SkyPostFx.Default.With(EnvPaletteStatic.Default);

        Assert.Equal((15f, 1f, 0.0018f), (sky.RayleighBaseHeight, sky.MieBaseHeight, sky.MieScatteringCoeff));
        Assert.Equal(SkyPostFx.Default.RayleighScatteringCoeff, sky.RayleighScatteringCoeff);
    }
}
