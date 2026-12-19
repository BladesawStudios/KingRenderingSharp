namespace KingRenderingSharp.Packing;

/// <summary>Picks the packer of a game, by its name or by what its dump looks like.</summary>
static class GamePackers
{
    /// <summary>The packer named by <c>--game</c>, or of the game the romfs is when none is named.</summary>
    public static IGamePacker For(string romfs, string? game) => (game?.ToLowerInvariant()) switch
    {
        "totk" => new TotkPacker(),
        "botw" => new BotwPacker(),
        null or "" => IsBotw(romfs) ? new BotwPacker() : new TotkPacker(),
        _ => throw new ArgumentException($"no game '{game}'; the games are totk and botw"),
    };

    // A Tears of the Kingdom dump keeps its packs zstd compressed, a Breath of the Wild dump does not.
    static bool IsBotw(string romfs) => File.Exists(Path.Combine(romfs, "Pack", "Bootup_Graphics.pack"));
}
