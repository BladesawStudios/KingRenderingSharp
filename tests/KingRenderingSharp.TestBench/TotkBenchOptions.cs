using KingRenderingSharp;

namespace KingRenderingSharp.TestBench;

/// <summary>The command-line knobs that only mean something to the TotK profile's sky and settings.</summary>
static class TotkBenchOptions
{
    public const string Usage = "[--palette <name>] [--shot <event_Ccut>] [--atmosphere <x>] [--tint <0-1>] [--haze <0-1>] [--fog <x>] [--cloud-brightness <x>] " +
        "[--flare-threshold <x>] [--cloud-weather <0-2>] [--cloud-layers <e.g. 101>] [--lowfog <0-1>] [--volumemask 0|1] [--shadowres <texels>] [--shadowfilter <texels>] [--charshadows 0|1] [--nofog 1] [--nohaze 1] [--merged 0|1] [--noclouds 1] [--static-clouds 1] [--noflare 1] [--nobodies 1] [--list-palettes 1] [--palette-info 1]";

    public static void Apply(KingRenderer renderer, IReadOnlyDictionary<string, string> options)
    {
        var totk = renderer.Totk;
        if (options.TryGetValue("palette", out var palette))
            totk.PaletteName = palette;
        if (options.TryGetValue("shot", out var shot))
        {
            totk.ShotName = shot;
            var found = renderer.Environment.Shots.Get(shot);
            Console.WriteLine(found?.ToString() ?? $"no cutscene shot named {shot}");
            found?.ApplySun(renderer.Lighting);
        }
        if (options.TryGetValue("atmosphere", out var atmosphere))
            totk.AtmosphereIntensity = float.Parse(atmosphere);
        if (options.TryGetValue("tint", out var tint))
            totk.SkyPaletteTint = float.Parse(tint);
        if (options.TryGetValue("haze", out var haze))
            totk.SkyHorizonHaze = float.Parse(haze);
        if (options.TryGetValue("fog", out var fog))
        {
            totk.UseSkyFog = true;
            totk.SkyFogStrength = float.Parse(fog);
        }
        // Key=value;... with a colour as r,g,b,a.
        if (options.TryGetValue("palette-set", out var paletteSet))
            foreach (string entry in paletteSet.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] part = entry.Split('=');
                double[] values = part[1].Split(',').Select(double.Parse).ToArray();
                totk.PaletteOverrides[part[0]] = values.Length == 1 ? values[0] : values.Cast<object?>().ToArray();
            }
        if (options.TryGetValue("saturation", out var saturation))
            totk.Saturation = float.Parse(saturation);
        if (options.TryGetValue("cloud-brightness", out var cloudBrightness))
            totk.CloudBrightness = float.Parse(cloudBrightness);
        if (options.TryGetValue("flare-threshold", out var flareThreshold))
            totk.LensFlareThreshold = float.Parse(flareThreshold);
        if (options.TryGetValue("cloud-weather", out var cloudWeather))
            totk.CloudWeatherSet = int.Parse(cloudWeather);
        if (options.TryGetValue("cloud-layers", out var cloudLayers))
            for (int i = 0; i < totk.CloudLayerEnabled.Length; i++)
                totk.CloudLayerEnabled[i] = i < cloudLayers.Length && cloudLayers[i] == '1';
        if (options.TryGetValue("lowfog", out var lowFog))
            totk.VolumeFogMask = float.Parse(lowFog);
        if (options.TryGetValue("volumemask", out var volumeMask))
            totk.UseVolumeMaskEffect = volumeMask != "0";
        if (options.TryGetValue("bounce", out var bounce))
            totk.GroundBounce = float.Parse(bounce);
        if (options.TryGetValue("shadowres", out var shadowRes))
            totk.ShadowResolution = int.Parse(shadowRes);
        if (options.TryGetValue("shadowfilter", out var shadowFilter))
            totk.ShadowFilterTexels = float.Parse(shadowFilter);
        if (options.TryGetValue("charshadows", out var characterShadows))
            totk.CharacterShadows = characterShadows != "0";
        if (options.TryGetValue("slope", out var slope))
            totk.ShadowSlopeOffset = float.Parse(slope);
        if (options.ContainsKey("nohaze"))
            totk.UseFieldHaze = false;
        if (options.TryGetValue("merged", out var merged))
            totk.MergedDraws = merged != "0";
        if (options.ContainsKey("nofog"))
            totk.UseFog = false;
        if (options.ContainsKey("noclouds"))
            totk.UseRealCloudDome = false;
        if (options.ContainsKey("static-clouds"))
            totk.AnimateClouds = false;
        if (options.ContainsKey("noflare"))
            totk.UseLensFlare = false;
        if (options.ContainsKey("nobodies"))
            totk.ShowSun = totk.ShowMoon = false;

        if (options.ContainsKey("list-palettes"))
            Console.WriteLine("palettes: " + string.Join(", ", renderer.Environment.Palettes.Names.Order()));
        if (options.ContainsKey("palette-info"))
        {
            var pal = renderer.Environment.Palettes.Get(totk.PaletteName);
            Console.WriteLine($"SkySunColor={pal.SkySunColor} intensity={pal.SkySunColorIntensity} noUse={pal.SkySunColorNoUse} " +
                $"Fog={pal.FogColor} BgDif={pal.BgDifColor}x{pal.BgDifIntensity}");
        }
    }
}
