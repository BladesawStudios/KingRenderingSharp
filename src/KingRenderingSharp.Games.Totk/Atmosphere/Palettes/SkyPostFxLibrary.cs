using System.Text.Json;
using KingRenderingSharp.Core.Logging;
using KingRenderingSharp.Games.Totk.Atmosphere.Clouds;
using KingRenderingSharp.Core.Rom;

namespace KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

/// <summary>Loads the sky and cloud post-fx from <c>Env/GameScene.Nin_NX_NVN.genvb.zs</c>.</summary>
internal static class SkyPostFxLibrary
{
    const string Archive = "Env/GameScene.Nin_NX_NVN.genvb.zs";



    public static (SkyPostFx Sky, CloudPostFx Cloud) Load(IRomAccess? rom)
    {
        var fallback = (Sky: SkyPostFx.Default, Cloud: CloudPostFx.Default);
        if (rom is null)
            return fallback;
        if (!rom.Exists(Archive))
        {
            Log.Info($"[SkyPostFxLibrary] no {Archive} - TotK Sky background falls back to hand-transcribed defaults.");
            return fallback;
        }

        try
        {
            byte[]? skyBytes = ReadEntry(rom, "master_field.baglsky");
            byte[]? cloudBytes = ReadEntry(rom, "master_field.baglclwd");
            if (skyBytes is null) Log.Warning("[SkyPostFxLibrary] 'postfx/master_field.baglsky' not found in genvb archive - using defaults for sky.");
            if (cloudBytes is null) Log.Warning("[SkyPostFxLibrary] 'postfx/master_field.baglclwd' not found in genvb archive - using defaults for clouds.");

            string json = PostFxAamp.ToJson(skyBytes, cloudBytes);
            using var doc = JsonDocument.Parse(json);
            var sky = doc.RootElement.TryGetProperty("sky", out var skyEl) ? SkyPostFx.FromJson(skyEl) : SkyPostFx.Default;
            var cloud = doc.RootElement.TryGetProperty("cloud", out var cloudEl) ? CloudPostFx.FromJson(cloudEl) : CloudPostFx.Default;


            Log.Info("[SkyPostFxLibrary] loaded real sky/cloud postfx from romfs.");
            return (sky, cloud);
        }
        catch (Exception ex)
        {
            Log.Warning($"[SkyPostFxLibrary] failed to load real postfx from romfs, using defaults: {ex.Message}");
            return fallback;
        }
    }

    static byte[]? ReadEntry(IRomAccess rom, string name)
    {
        string path = $"{Archive}//postfx/{name}";
        return rom.Exists(path) ? rom.ReadAllBytesNested(path).ToArray() : null;
    }
}
