using KingRenderingSharp.Content.Graphics.Contracts;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Games.Totk.Atmosphere;
using KingRenderingSharp.Games.Totk.Gloom;
using KingRenderingSharp.Games.Totk.Terrain;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Graph.Pipeline.Frame;

namespace KingRenderingSharp.Games.Totk;

/// <summary>Tears of the Kingdom as a renderer runs it: the profile, the game's palettes and atmosphere data, the live settings they are resolved with, and the host's terrain and gloom.</summary>
internal sealed class TotkRuntime(IRomAccess? rom) : IGameRuntime
{
    DeferredPipeline? _pipeline;

    public IGameProfile Profile { get; } = new TotkProfile();

    public RenderEnvironment Environment { get; } = RenderEnvironment.Load(rom);

    public TotkEnvironmentSettings Settings { get; } = new();

    public ITerrainHost? Terrain { get; set; }

    // The host's gloom, composed into the G-buffer with the game's own programs; null for none.
    public IGloomSource? Gloom { get; set; }

    public bool EnableDecompilerCorrections => true;

    public TerrainShading TerrainShading => Graph.Terrain;

    public CaveShading CaveShading => Graph.Cave;

    public DepthsShading DepthsShading => Graph.Depths;

    TotkFrameGraph Graph => _pipeline?.Graph as TotkFrameGraph ?? throw new InvalidOperationException("The runtime has not been prepared against a pipeline.");

    public void Prepare(DeferredPipeline pipeline, CommonSettings settings)
    {
        _pipeline = pipeline;
        // The atmosphere bake is scene-independent and about 600 draw calls, so it runs once against the palette that will be used.
        pipeline.PrepareEnvironment(Environment.Resolve(Settings));
    }

    public IFrameEnvironment Resolve(CommonSettings settings) => Environment.Resolve(Settings, Terrain, Gloom);

    public EffectSurround? Surroundings(CommonSettings settings) =>
        Settings.UseFieldHaze && settings.Light.Background == BackgroundMode.Sky ? new EffectSurround(FieldHaze.File, FieldHaze.Sets) : null;
}
