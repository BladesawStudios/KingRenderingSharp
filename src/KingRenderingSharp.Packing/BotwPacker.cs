using KingRenderingSharp.Core.Storage;

namespace KingRenderingSharp.Packing;

/// <summary>Breath of the Wild has the deferred passes and nothing else that belongs to no model, and its actors have no variations of their own.</summary>
sealed class BotwPacker : IGamePacker
{
    public string DeferredModel => "SystemModel";

    public int ExportSystem(string romfs, SystemFolders layout, Action<string> log)
    {
        try
        {
            DeferredExporter.Export(romfs, DeferredModel, layout, log);
        }
        catch (Exception exception)
        {
            log($"[system] step 'deferred passes' failed: {exception}");
            return 1;
        }

        return Directory.Exists(layout.DeferredMaterials) ? 0 : 1;
    }

    public int ExportEffects(string romfs, CacheLayout layout, Action<string> log) => 0;

    public IReadOnlyList<(string Clip, float Frame)> Variations(string romfs, IReadOnlyList<string>? layers, string actor) => [];
}
