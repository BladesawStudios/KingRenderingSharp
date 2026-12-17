using KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

namespace KingRenderingSharp.Games.Totk.Tests;

public class DemoShotTests
{
    static EnvPalette Raw(params (string Key, object? Value)[] fields) => new("shot", fields.ToDictionary(f => f.Key, f => f.Value));

    [Fact]
    public void AValueCountsOnlyWhenItsFlagIsSet()
    {
        var shot = DemoShot.From("shot", Raw(("IsFog", false), ("FogDensity", 0.1), ("IsFogNear", true), ("FogNear", 3.0)));

        Assert.Null(shot.FogDensity);
        Assert.Equal(3f, shot.FogStart);
    }

    [Fact]
    public void FogOverridesLeaveTheRestOfThePaletteAlone()
    {
        var palette = Raw(("FogColor", new object?[] { 0.5, 0.25, 0.125, 0.2 }), ("FogStart", 1.0), ("FogEnd", 300.0));
        var shot = DemoShot.From("shot", Raw(("IsFog", true), ("FogDensity", 0.8), ("IsFogFar", true), ("FogFar", 50.0)));

        var result = shot.ApplyFog(palette);

        Assert.Equal(0.8f, result.FogDensity);
        Assert.Equal(palette.FogColor, result.FogColor);
        Assert.Equal((1f, 50f), (result.FogStart, result.FogEnd));
    }
}

public class DemoShotSunScaleTests
{
    static DemoShot Shot(params (string Key, object? Value)[] fields) =>
        DemoShot.From("shot", new EnvPalette("shot", fields.ToDictionary(f => f.Key, f => f.Value)));

    [Fact]
    public void TheCharacterSunScaleIsAColour()
    {
        Assert.Null(Shot(("CharMainLightScale", 2.0)).CharacterSunScale);
        Assert.Equal(new System.Numerics.Vector3(2f), Shot(("IsCharMainLightScale", true), ("CharMainLightScale", 2.0)).CharacterSunScale);
        Assert.Equal(new System.Numerics.Vector3(1f, 2f, 4f), Shot(("IsCharMainLightScale", true), ("CharMainLightScale", 2.0),
            ("IsCharMainLightScaleRGB", true), ("CharMainLightScaleR", 0.5), ("CharMainLightScaleB", 2.0)).CharacterSunScale);
    }
}
