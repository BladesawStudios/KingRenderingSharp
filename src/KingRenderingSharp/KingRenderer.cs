using System.Numerics;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Assets.Baking;
using KingRenderingSharp.Content.Assets.Textures;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Hosting.Content;
using KingRenderingSharp.Hosting.Views;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Games.Totk;
using KingRenderingSharp.Games.Totk.Atmosphere;
using KingRenderingSharp.Games.Totk.Gloom;
using KingRenderingSharp.Games.Totk.Terrain;
using KingRenderingSharp.Content.Rendering;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Scene;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Effects;

namespace KingRenderingSharp;

/// <summary>
/// The whole live renderer in one object: a pipeline, the world it is lit by, the scene placed in it, and a view to draw it
/// into.
/// </summary>
public sealed class KingRenderer : IDisposable
{
    readonly GpuApi _gl;
    readonly ModelFactory _models;
    readonly BakeAttachment _bakes;
    readonly KingContent _content;
    readonly TotkRuntime _totk;
    readonly IGameRuntime _runtime;

    public CacheLayout Cache { get; }
    public RenderEnvironment Environment => _totk.Environment;
    public LightingContext Lighting { get; } = new();
    public TotkSettings Totk => _totk.Settings;
    public DeferredPipeline Pipeline { get; }

    /// <summary>The actors, instance batches and particle effects drawn.</summary>
    public KingScene Scene { get; }

    public SceneView View { get; }

    public ExternalTextures ExternalTextures { get; }

    public SharedTextures SharedTextures { get; }

    // The game's terrain programs, for a host that hands its terrain over (Terrain); null when the pipeline is not TotK's.
    public TerrainShading? TerrainShading => _totk.TerrainShading;

    // The game's programs for a crbin mesh, for a host that draws caves, sky islands and the like; null when the pipeline is not TotK's.
    public CaveShading? CaveShading => _totk.CaveShading;

    public DepthsShading? DepthsShading => _totk.DepthsShading;

    public ulong FrameId { get; private set; }

    public float AoRadius { get; set; } = 0.035f;
    public float ShadowBias { get; set; } = 0.0015f;

    public (int ActorIndex, int ShapeIndex)? Highlight { get; set; }

    public KingRenderer(GpuApi gl, CacheLayout cache, IRomAccess? rom, RenderEnvironment? environment = null, int initialWidth = 1280, int initialHeight = 720)
    {
        GLDebug.GLInit(gl);
        if (!cache.HasSystemAssets)
            throw new InvalidOperationException(
                $"The cache at '{cache.Root}' has no system assets yet. Run IModelPreparer.EnsureSystemAssetsAsync against the romfs first.");

        _gl = gl;
        Cache = cache;
        var effects = new SceneEffects(gl, cache);
        _content = new KingContent(cache);
        _runtime = _totk = new TotkRuntime(rom, environment);

        using (GLHostState.Enter(gl))
        {
            Pipeline = new DeferredPipeline(gl, _content.Stores, initialWidth, initialHeight, _runtime.Profile);
            View = new SceneView(gl, Pipeline);
            ExternalTextures = new ExternalTextures(gl);
            SharedTextures = new SharedTextures(gl);
            SharedTextures.Residency = Pipeline.Drawer.Merged.Residency;
            _models = new ModelFactory(gl, Pipeline.Programs, _content, ExternalTextures, SharedTextures, _runtime, Pipeline.Drawer.Merged);
            Scene = new KingScene(gl, Pipeline, _models, effects);
            _bakes = new BakeAttachment(gl, cache);
            _runtime.Prepare(Pipeline, Lighting);
        }
    }

    public bool CompactModelVertices
    {
        get => _models.CompactVertices;
        set => _models.CompactVertices = value;
    }

    /// <summary>The largest a model's texture may be in pixels on its longest side, the levels above it left out of the card; 0 for no limit. Applies to models loaded after it is set.</summary>
    public int TextureMaxSize
    {
        get => _models.TextureMaxSize;
        set => _models.TextureMaxSize = value;
    }

    public BakeLibrary Bakes => _bakes.Library;

    public IReadOnlyList<string> AttachBake(InstanceBatch batch, IReadOnlyList<ulong> hashes) => _bakes.Attach(batch, hashes);

    public void ApplyBake(InstanceBatch batch, BakeActor?[] perInstance) => _bakes.Apply(batch, perInstance);

    public (BakeActor?[] PerInstance, IReadOnlyList<string> Missing) FindBakes(IReadOnlyList<ulong> hashes) => _bakes.Find(hashes);

    public ShadowFocus? ShadowFocus { get; set; }

    public IReadOnlyList<ShadowFocus>? ShadowCascades { get; set; }

    // The view depths at which the first cascades end, in metres. Each of those cascades is fitted to the slice of the view from the one before to its end and drawn afresh every
    // frame, and the cascades after them are the ShadowCascades' own regions, kept between frames.
    public IReadOnlyList<float>? ShadowSliceEnds { get; set; }

    public ITerrainHost? Terrain
    {
        get => _totk.Terrain;
        set => _totk.Terrain = value;
    }

    // The host's gloom, composed into the G-buffer with the game's own programs; null for none.
    public IGloomSource? Gloom
    {
        get => _totk.Gloom;
        set => _totk.Gloom = value;
    }

    public bool Advance(float deltaSeconds) => Scene.Advance(deltaSeconds);

    public (Vector3 Center, float Radius) FrameFor(Camera camera)
    {
        var (center, radius) = RenderActor.CombinedBounds(Scene.Actors.Where(a => a.Visible));
        var framing = SceneFramingCalculator.ForModelRadius(radius);
        AoRadius = framing.AoRadius;
        ShadowBias = framing.ShadowBias;
        camera.NearPlane = framing.Near;
        camera.FarPlane = framing.Far;
        return (center, radius);
    }

    public FrameRequest BuildRequest(Camera camera, float deltaSeconds)
    {
        FrameId++;
        foreach (var actor in Scene.Actors)
            actor.ApplyMaterialAnimations();
        var inputs = RenderActor.BuildRenderInputs(Scene.Actors, deltaSeconds, FrameId);
        if (_runtime.Surroundings(Lighting) is { } around)
            Scene.Effects.Surround(around.File, around.Sets, camera.Eye);
        else
            Scene.Effects.ClearSurroundings();
        return new FrameRequest(camera, Lighting, _runtime.Resolve(Lighting), inputs,
            AoRadius, ShadowBias, Highlight, Scene.Instances, ShadowFocus, ShadowCascades, ShadowSliceEnds) { Effects = Scene.Effects };
    }

    public uint? Render(Camera camera, int width, int height, float deltaSeconds)
    {
        // A host's ground is something to draw on its own: a cave, a sky island or a shrine has no placed actors.
        if (!Scene.Actors.Any(a => a.Visible) && !Scene.Instances.Any(b => b.Visible.Count > 0) && Terrain is null && Scene.Effects.Instances.Count == 0)
            return null;

        using var _ = GLHostState.Enter(_gl);
        var request = BuildRequest(camera, deltaSeconds);
        View.Render(request, width, height);
        return View.OutputTexture;
    }

    public void ReleaseTargets()
    {
        using var _ = GLHostState.Enter(_gl);
        View.ReleaseTargets();
    }

    public void Dispose()
    {
        using var _ = GLHostState.Enter(_gl);
        // Ahead of everything that deletes a texture: handles still resident then keep their textures on the card.
        Pipeline.Drawer.Merged.Residency.ReleaseAll(_gl);
        Scene.Dispose();
        View.Dispose();
        ExternalTextures.Dispose();
        SharedTextures.Dispose();
        _bakes.Dispose();
        Pipeline.Dispose();
        _content.Dispose();
    }
}
