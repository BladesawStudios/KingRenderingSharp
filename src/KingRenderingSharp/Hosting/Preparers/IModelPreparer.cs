using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.Hosting.Preparers;

/// <summary>The offline half of the renderer, behind one seam so a host can choose how it runs. Safe to call from any thread; never touches GL.</summary>
public interface IModelPreparer
{
    /// <summary>Builds the assets every model of the game needs; <paramref name="game"/> is "botw" for Breath of the Wild and otherwise Tears of the Kingdom.</summary>
    Task EnsureSystemAssetsAsync(string romfsRoot, CacheLayout cache, Action<string>? log = null, CancellationToken cancellationToken = default, string? game = null);

    /// <summary>Prepares the actor or model and returns what to add to a scene: the model's name and the clips the actor's own files hold, read here so the GL thread never touches the romfs.</summary>
    Task<PreparedActor> PrepareAsync(PrepareRequest request, Action<string>? log = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PrepareOutcome>> PrepareManyAsync(PrepareBatchRequest request, Action<PrepareOutcome>? onOutcome = null,
        Action<string>? log = null, CancellationToken cancellationToken = default);
}
