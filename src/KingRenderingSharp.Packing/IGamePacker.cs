using KingRenderingSharp.Core.Storage;

namespace KingRenderingSharp.Packing;

/// <summary>What differs between the games when a romfs is turned into a cache: the data that belongs to no model, the model the deferred passes are read from, and what an actor adds to its own look.</summary>
interface IGamePacker
{
    /// <summary>Writes the data of the game that belongs to no model into the cache's loose folders, for the sealer to fold into the system pack.</summary>
    /// <returns>0 when the renderer can start from what was written.</returns>
    int ExportSystem(string romfs, SystemFolders layout, Action<string> log);

    /// <summary>Makes what the renderer plays itself from the romfs, after the system pack is there; nothing for a game that has none.</summary>
    int ExportEffects(string romfs, CacheLayout layout, Action<string> log);

    /// <summary>The model of the game's file that holds its deferred resolve passes.</summary>
    string DeferredModel { get; }

    /// <summary>The model clips the actor's own files hold, read through the mod folders laid over the romfs, with the frame each is held at; none for a game whose actors have none.</summary>
    IReadOnlyList<(string Clip, float Frame)> Variations(string romfs, IReadOnlyList<string>? layers, string actor);
}
