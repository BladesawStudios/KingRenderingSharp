using KingRenderingSharp.Content.Assets.Baking;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Features;
using KingRenderingSharp.Games.Botw;
using KingRenderingSharp.Games.Totk;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Hosting.Content;

namespace KingRenderingSharp;

/// <summary>The one place that maps a game to its runtime and to what the host may use of it; the layer that sees both games.</summary>
internal static class GameRuntimes
{
    public static IGameRuntime Create(KingGame game, IRomAccess? rom) => game switch
    {
        KingGame.Totk => new TotkRuntime(rom),
        KingGame.Botw => new BotwRuntime(),
        _ => throw new ArgumentOutOfRangeException(nameof(game), game, null),
    };

    /// <summary>The features of the runtime's game, and the baked lighting TotK's come with; the other game's are null.</summary>
    /// <summary>The settings of the runtime's game next to the ones every game has.</summary>
    public static RenderSettings CreateSettings(IGameRuntime runtime) => runtime switch
    {
        TotkRuntime totk => new(totk.Settings, null),
        BotwRuntime botw => new(null, botw.Settings),
        _ => throw new ArgumentException($"No settings are known for {runtime.GetType().Name}.", nameof(runtime)),
    };

    public static (TotkFeatures? Totk, BotwFeatures? Botw, BakeAttachment? Bakes) CreateFeatures(IGameRuntime runtime, GpuApi gl, CacheLayout cache)
    {
        switch (runtime)
        {
            case TotkRuntime totk:
                var bakes = new BakeAttachment(gl, cache);
                return (new TotkFeatures(totk, bakes), null, bakes);
            case BotwRuntime botw:
                return (null, new BotwFeatures(), null);
            default:
                throw new ArgumentException($"No features are known for {runtime.GetType().Name}.", nameof(runtime));
        }
    }
}
