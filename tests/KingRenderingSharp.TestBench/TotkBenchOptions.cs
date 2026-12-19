namespace KingRenderingSharp.TestBench;

/// <summary>The command-line knobs of the TotK profile that are not settings: a cutscene shot that aims the sun, and what a palette holds.</summary>
static class TotkBenchOptions
{
    public const string Usage = "[--shot <event_Ccut>] [--list-palettes 1] [--palette-info 1]";

    // The shot lays its fog over the palette and aims the sun, so it goes in before the settings that may move the sun again.
    public static void ApplyShot(KingRenderer renderer, IReadOnlyDictionary<string, string> options)
    {
        if (renderer.Totk is null || renderer.Settings.Totk is not { } totk || !options.TryGetValue("shot", out var shot))
            return;
        totk.ShotName = shot;
        var found = renderer.Totk.Shots.Get(shot);
        Console.WriteLine(found?.ToString() ?? $"no cutscene shot named {shot}");
        found?.ApplySun(renderer.Settings);
    }

    public static void Report(KingRenderer renderer, IReadOnlyDictionary<string, string> options)
    {
        if (renderer.Totk is null || renderer.Settings.Totk is not { } totk)
            return;
        if (options.ContainsKey("list-palettes"))
            Console.WriteLine("palettes: " + string.Join(", ", renderer.Totk.Palettes.Names.Order()));
        if (options.ContainsKey("palette-info"))
        {
            var pal = renderer.Totk.Palettes.Get(totk.PaletteName);
            Console.WriteLine($"SkySunColor={pal.SkySunColor} intensity={pal.SkySunColorIntensity} noUse={pal.SkySunColorNoUse} " +
                $"Fog={pal.FogColor} BgDif={pal.BgDifColor}x{pal.BgDifIntensity}");
        }
    }
}
