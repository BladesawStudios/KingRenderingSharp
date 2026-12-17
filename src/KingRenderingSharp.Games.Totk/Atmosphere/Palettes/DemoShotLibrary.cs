using KingRenderingSharp.Core.Logging;
using KingRenderingSharp.Core.Rom;

namespace KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

/// <summary>The game's per-shot cutscene lighting, from <c>Pack/DemoPalette.pack.zs</c>, named <c>&lt;event&gt;_C&lt;cut&gt;</c>.</summary>
public sealed class DemoShotLibrary
{
    const string Pack = "Pack/DemoPalette.pack.zs";
    const string EntryDirectory = "WorldMgr/ResDemoPalette";
    const string EntrySuffix = ".game__wm__ResDemoPalette.bgyml";

    readonly Dictionary<string, DemoShot> _byName = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Names => _byName.Keys;

    public DemoShot? Get(string? name) => name is not null && _byName.TryGetValue(name, out var shot) ? shot : null;

    public static DemoShotLibrary Load(IRomAccess? rom)
    {
        var library = new DemoShotLibrary();
        if (rom is null || !rom.Exists(Pack))
            return library;

        foreach (string entry in rom.Enumerate($"{Pack}//{EntryDirectory}", "*" + EntrySuffix))
        {
            string name = Path.GetFileName(entry)[..^EntrySuffix.Length];
            if (EnvPalette.FromByml(rom.ReadByml(entry)) is Dictionary<string, object?> raw)
                library._byName[name] = DemoShot.From(name, new EnvPalette(name, raw));
        }
        Log.Info($"[DemoShotLibrary] loaded {library._byName.Count} shots from '{Pack}'.");
        return library;
    }
}
