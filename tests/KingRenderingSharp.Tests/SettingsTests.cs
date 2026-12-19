using System.Numerics;
using System.Reflection;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Games.Botw;
using KingRenderingSharp.Games.Totk.Atmosphere;

namespace KingRenderingSharp.Tests;

public class SettingsTests
{
    static RenderSettings Both() => new(new TotkEnvironmentSettings(), new BotwEnvironmentSettings());

    static IEnumerable<SettingsGroup> Groups(RenderSettings settings) => settings.AllGroups.Select(g => g.Group);

    // The property of a group that is not itself a setting: the change counter, and the open-ended palette overrides.
    static bool IsSetting(PropertyInfo p) => p.Name is not ("Version" or "PaletteOverrides");

    [Fact]
    public void EverySettingsPropertyIsDescribed()
    {
        var undescribed = Groups(Both()).SelectMany(g => g.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance), (g, p) => (g, p))
            .Where(x => IsSetting(x.p) && x.p.GetCustomAttribute<SettingAttribute>() is null)
            .Select(x => $"{x.g.GetType().Name}.{x.p.Name}").ToArray();
        Assert.Empty(undescribed);
    }

    [Fact]
    public void AGameSettingNamesItsSource()
    {
        var unsourced = Both().Describe().Where(s => s.Origin == SettingOrigin.Game && !s.Description.Contains("game", StringComparison.OrdinalIgnoreCase)).Select(s => s.Path).ToArray();
        Assert.Empty(unsourced);
    }

    [Fact]
    public void AChangeBumpsItsGroupsVersionAndNoOtherChange()
    {
        var settings = Both();
        int before = settings.Shadows.Version, light = settings.Light.Version;
        settings.Shadows.Resolution = 2048;
        Assert.Equal(before + 1, settings.Shadows.Version);
        settings.Shadows.Resolution = 2048;
        Assert.Equal(before + 1, settings.Shadows.Version);
        Assert.Equal(light, settings.Light.Version);
    }

    [Fact]
    public void ChangingPaletteOverridesCountsAsAChange()
    {
        var totk = new TotkEnvironmentSettings();
        int before = totk.Version;
        totk.PaletteOverrides.SetFloat("BloomIntensity", 0.5f);
        totk.PaletteOverrides.SetColor("Cloud1.ColorHilight", new Vector4(1, 0, 0, 1));
        Assert.Equal(before + 2, totk.Version);
        totk.PaletteOverrides.Remove("BloomIntensity");
        Assert.Single(totk.PaletteOverrides);
    }

    [Fact]
    public void JsonRoundTripsEverySetting()
    {
        var source = Both();
        source.Shadows.Resolution = 2048;
        source.Light.BackgroundColor = new Vector3(0.1f, 0.2f, 0.3f);
        source.Light.Background = KingRenderingSharp.Content.Rendering.Lighting.BackgroundMode.Sky;
        source.Totk!.PaletteName = "Some_Palette";
        source.Totk.CloudSeconds = 12.5f;
        source.Totk.CloudWind = new Vector2(0.3f, -0.4f);
        source.Totk.CloudLayer1Enabled = false;
        source.Totk.PaletteOverrides.SetColor("Cloud1.ColorHilight", new Vector4(1, 0, 0, 1));
        source.Botw!.DebugPreShading = 3;

        var copy = Both();
        copy.LoadJson(source.ToJson());

        Assert.Equal(source.ToJson(), copy.ToJson());
        Assert.Equal(2048, copy.Shadows.Resolution);
        Assert.Equal(new Vector2(0.3f, -0.4f), copy.Totk!.CloudWind);
        Assert.False(copy.Totk.CloudLayer1Enabled);
    }

    [Fact]
    public void APresetIgnoresUnknownKeysAndKeepsWhatItLacks()
    {
        var settings = Both();
        settings.LoadJson("""{ "Shadows": { "Resolution": 1024, "FromTheFuture": 7 }, "Nowhere": { "X": 1 } }""");
        Assert.Equal(1024, settings.Shadows.Resolution);
        Assert.Equal(1f, settings.Post.Saturation);
    }

    [Fact]
    public void SetTakesAPathAndText()
    {
        var settings = Both();
        Assert.True(settings.Set("Light.SunElevation", "0.25"));
        Assert.True(settings.Set("Light.BackgroundColor", "0.25,0.25,0.3"));
        Assert.True(settings.Set("Totk.UseRealCloudDome", "false"));
        Assert.True(settings.Set("Totk.PaletteOverrides.Cloud0.ColorBase", "1,0,0,1"));
        Assert.False(settings.Set("Light.Nothing", "1"));
        Assert.Equal(0.25f, settings.Light.SunElevation);
        Assert.False(settings.Totk!.UseRealCloudDome);
        Assert.Single(settings.Totk.PaletteOverrides);
    }

    [Fact]
    public void ADefaultSettingLeavesTheGamesPictureAlone()
    {
        var settings = Both();
        Assert.Equal(1f, settings.Post.Saturation);
        Assert.Equal(1f, settings.Camera.Exposure);
        Assert.Equal(1f, settings.Light.AmbientScale);
        Assert.Equal(1f, settings.Totk!.CloudBrightness);
        Assert.Equal(0f, settings.Totk.SkyHorizonHaze);
    }

    [Fact]
    public void ChangesNameTheGroupsThatMovedSinceTheLastFrame()
    {
        var settings = Both();
        Assert.Equal(settings.AllGroups.Count(), settings.TakeChanges().Groups.Count);
        Assert.Empty(settings.TakeChanges().Groups);
        settings.Post.Saturation = 0.5f;
        settings.Totk!.PaletteOverrides.SetFloat("BloomIntensity", 2f);
        Assert.Equal(["Post", "Totk"], settings.TakeChanges().Groups);
    }

    [Fact]
    public void TheCascadesAreSettingsThatTakeTextAndSurviveAPreset()
    {
        var settings = Both();
        Assert.True(settings.Set("Shadows.SliceEnds", "16,64"));
        Assert.True(settings.Set("Shadows.Cascades", "[{\"Center\":{\"X\":1,\"Y\":2,\"Z\":3},\"Radius\":64},{\"Center\":{\"X\":0,\"Y\":0,\"Z\":0},\"Radius\":256}]"));
        Assert.True(settings.Set("Shadows.Focus", "{\"Center\":{\"X\":0,\"Y\":1,\"Z\":0},\"Radius\":5}"));
        Assert.Equal([16f, 64f], settings.Shadows.SliceEnds);
        Assert.Equal(new ShadowFocus(new Vector3(1, 2, 3), 64f), settings.Shadows.Cascades![0]);

        var copy = Both();
        copy.LoadJson(settings.ToJson());
        Assert.Equal(settings.Shadows.Cascades, copy.Shadows.Cascades);
        Assert.Equal(settings.Shadows.Focus, copy.Shadows.Focus);

        Assert.True(settings.Set("Shadows.Cascades", ""));
        Assert.Null(settings.Shadows.Cascades);
    }

    [Fact]
    public void AListThatIsTheSameAsTheLastIsNotAChange()
    {
        var shadows = Both().Shadows;
        shadows.SliceEnds = [16f, 64f];
        int version = shadows.Version;
        shadows.SliceEnds = new List<float> { 16f, 64f };
        Assert.Equal(version, shadows.Version);
        shadows.SliceEnds = [16f, 65f];
        Assert.Equal(version + 1, shadows.Version);
    }
}
