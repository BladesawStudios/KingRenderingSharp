using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Assets.Baking;
using KingRenderingSharp.Games.Totk;
using KingRenderingSharp.Games.Totk.Atmosphere;
using KingRenderingSharp.Games.Totk.Atmosphere.Palettes;
using KingRenderingSharp.Games.Totk.Gloom;
using KingRenderingSharp.Games.Totk.Terrain;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Hosting.Content;

namespace KingRenderingSharp.Features;

/// <summary>What only a renderer made for Tears of the Kingdom has: its palettes and cutscene shots, the programs its terrain and caves are drawn with, a host's terrain and gloom, and baked lighting.</summary>
public sealed class TotkFeatures
{
    readonly TotkRuntime _runtime;
    readonly BakeAttachment _bakes;

    internal TotkFeatures(TotkRuntime runtime, BakeAttachment bakes)
    {
        _runtime = runtime;
        _bakes = bakes;
    }

    public TotkSettings Settings => _runtime.Settings;

    public EnvPaletteLibrary Palettes => _runtime.Environment.Palettes;

    public DemoShotLibrary Shots => _runtime.Environment.Shots;

    /// <summary>The game's terrain programs, for a host that hands its terrain over (<see cref="TerrainHost"/>).</summary>
    public TerrainShading Terrain => _runtime.TerrainShading;

    /// <summary>The game's programs for a crbin mesh, for a host that draws caves, sky islands and the like.</summary>
    public CaveShading Cave => _runtime.CaveShading;

    public DepthsShading Depths => _runtime.DepthsShading;

    public ITerrainHost? TerrainHost
    {
        get => _runtime.Terrain;
        set => _runtime.Terrain = value;
    }

    /// <summary>The host's gloom, composed into the G-buffer with the game's own programs; null for none.</summary>
    public IGloomSource? Gloom
    {
        get => _runtime.Gloom;
        set => _runtime.Gloom = value;
    }

    public BakeLibrary Bakes => _bakes.Library;

    public IReadOnlyList<string> AttachBake(InstanceBatch batch, IReadOnlyList<ulong> hashes) => _bakes.Attach(batch, hashes);

    public void ApplyBake(InstanceBatch batch, BakeActor?[] perInstance) => _bakes.Apply(batch, perInstance);

    public (BakeActor?[] PerInstance, IReadOnlyList<string> Missing) FindBakes(IReadOnlyList<ulong> hashes) => _bakes.Find(hashes);
}
