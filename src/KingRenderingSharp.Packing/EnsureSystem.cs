using KingRenderingSharp.Core.Storage;

namespace KingRenderingSharp.Packing;

/// <summary>Builds the system pack of a cache from a romfs unless it is there, and what the renderer plays itself: the data of the game that belongs to no model, written in
/// the cache once, which the preparers of models then share.</summary>
static class EnsureSystem
{
    public static int Run(string romfs, CacheLayout layout, IGamePacker packer, Action<string> log)
    {
        int exit = Pack(romfs, layout, packer, log);
        return exit != 0 ? exit : packer.ExportEffects(romfs, layout, log);
    }

    static int Pack(string romfs, CacheLayout layout, IGamePacker packer, Action<string> log)
    {
        if (File.Exists(layout.SystemPack)) return 0;
        // Preparer processes start together, so the one that gets here first makes the pack and the others wait and find it there.
        using CacheLock gate = CacheLock.Acquire(layout, "system-assets");
        if (File.Exists(layout.SystemPack)) return 0;
        SystemFolders folders = new(layout);
        folders.Clear();
        int exit = packer.ExportSystem(romfs, folders, log);
        int result = exit != 0 ? exit : SystemSealer.Seal(folders, log);
        folders.Clear();
        return result;
    }
}
