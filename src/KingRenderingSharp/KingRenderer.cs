using System.Numerics;
using KingRenderingSharp.Content.Assets.Textures;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Features;
using KingRenderingSharp.Hosting.Content;
using KingRenderingSharp.Hosting.Views;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Content.Rendering;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Scene;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Effects;

namespace KingRenderingSharp;

/// <summary>
/// The whole live renderer for one game in one object: a pipeline, the world it is lit by, the scene placed in it, and a view to draw it
/// into.
/// </summary>
/// <remarks>
/// A renderer is made for one game and keeps it. What only that game has is on <see cref="Totk"/> or <see cref="Botw"/>, and the other is null.
/// </remarks>
public sealed partial class KingRenderer : IDisposable
{
    readonly GpuApi _gl;
    readonly ModelFactory _models;
    readonly BakeAttachment? _bakes;
    readonly KingContent _content;
    readonly IGameRuntime _runtime;

    public KingGame Game { get; }
    public CacheLayout Cache { get; }
    /// <summary>What a host can change about how this renderer draws; a change takes effect on the next frame.</summary>
    public RenderSettings Settings { get; }

    internal DeferredPipeline Pipeline { get; }

    /// <summary>The actors, instance batches and particle effects drawn.</summary>
    public KingScene Scene { get; }

    internal SceneView View { get; }

    /// <summary>The texture coordinates to draw <see cref="Render"/>'s texture with, as (top-left, bottom-right); a view mode may flip it.</summary>
    public (System.Numerics.Vector2 Uv0, System.Numerics.Vector2 Uv1) OutputUv => View.ImGuiUv;

    /// <summary>Looks into the last frame: the buffers, timings and draw counts, for a tool that inspects it.</summary>
    public RendererDiagnostics Diagnostics { get; }

    internal ExternalTextures ExternalTextures { get; }

    internal SharedTextures SharedTextures { get; }

    /// <summary>What only Tears of the Kingdom has; null for another game.</summary>
    public TotkFeatures? Totk { get; }

    /// <summary>What only Breath of the Wild has; null for another game.</summary>
    public BotwFeatures? Botw { get; }

    public ulong FrameId { get; private set; }


    public (int ActorIndex, int ShapeIndex)? Highlight { get; set; }

    public KingRenderer(GpuApi gl, KingGame game, CacheLayout cache, IRomAccess? rom, int initialWidth = 1280, int initialHeight = 720)
    {
        GLDebug.GLInit(gl);
        if (!cache.HasSystemAssets)
            throw new InvalidOperationException(
                $"The cache at '{cache.Root}' has no system assets yet. Run IModelPreparer.EnsureSystemAssetsAsync against the romfs first.");

        _gl = gl;
        Game = game;
        Cache = cache;
        var effects = new SceneEffects(gl, cache);
        _content = new KingContent(cache);
        _runtime = GameRuntimes.Create(game, rom);
        Settings = GameRuntimes.CreateSettings(_runtime);

        using (GLHostState.Enter(gl))
        {
            Pipeline = new DeferredPipeline(gl, _content.Stores, initialWidth, initialHeight, _runtime.Profile);
            View = new SceneView(gl, Pipeline);
            Diagnostics = new RendererDiagnostics(this);
            ExternalTextures = new ExternalTextures(gl);
            SharedTextures = new SharedTextures(gl);
            SharedTextures.Residency = Pipeline.Drawer.Merged.Residency;
            _models = new ModelFactory(gl, Pipeline.Programs, _content, ExternalTextures, SharedTextures, _runtime, Pipeline.Drawer.Merged, Settings);
            Scene = new KingScene(gl, Pipeline, _models, effects);
            _runtime.Prepare(Pipeline, Settings);
        }

        (Totk, Botw, _bakes) = GameRuntimes.CreateFeatures(_runtime, gl, cache);
    }

    public bool Advance(float deltaSeconds) => Scene.Advance(deltaSeconds);

    /// <summary>The middle and the radius of the visible actors, with the camera's near and far planes set to suit that size. Changes nothing else; for the AO radius and bias that go with a size, turn on <see cref="ShadowSettings.AutoFrame"/>.</summary>
    public (Vector3 Center, float Radius) FrameFor(Camera camera)
    {
        var (center, radius) = RenderActor.CombinedBounds(Scene.Actors.Where(a => a.Visible));
        var framing = SceneFramingCalculator.ForModelRadius(radius);
        camera.NearPlane = framing.Near;
        camera.FarPlane = framing.Far;
        return (center, radius);
    }

    // The framing of every visible actor and instance batch together.
    SceneFraming SceneFraming()
    {
        var (_, radius) = RenderActor.CombinedBounds(Scene.Actors.Where(a => a.Visible));
        foreach (var batch in Scene.Instances)
            radius = MathF.Max(radius, (batch.BoundsMax - batch.BoundsMin).Length() * 0.5f);
        return SceneFramingCalculator.ForModelRadius(radius);
    }

    /// <summary>Raised on the render thread at the start of a frame, with the groups of <see cref="Settings"/> changed since the last one; a change takes effect on that frame.</summary>
    public event Action<SettingsChange>? SettingsChanged;

    internal FrameRequest BuildRequest(Camera camera, float deltaSeconds)
    {
        FrameId++;
        if (Settings.TakeChanges() is { Groups.Count: > 0 } change)
            SettingsChanged?.Invoke(change);
        foreach (var actor in Scene.Actors)
            actor.ApplyMaterialAnimations();
        var inputs = RenderActor.BuildRenderInputs(Scene.Actors, deltaSeconds, FrameId);
        if (_runtime.Surroundings(Settings) is { } around)
            Scene.Effects.Surround(around.File, around.Sets, camera.Eye);
        else
            Scene.Effects.ClearSurroundings();
        return new FrameRequest(camera, Settings, _runtime.Resolve(Settings), inputs,
            Highlight, Scene.Instances, Settings.Shadows.Focus, Settings.Shadows.Cascades, Settings.Shadows.SliceEnds)
        {
            Effects = Scene.Effects,
            Framing = Settings.Shadows.AutoFrame ? SceneFraming() : null,
        };
    }

    public uint? Render(Camera camera, int width, int height, float deltaSeconds, bool drawEmpty = false)
    {
        // A host's ground is something to draw on its own: a cave, a sky island or a shrine has no placed actors.
        if (!drawEmpty && !Scene.Actors.Any(a => a.Visible) && !Scene.Instances.Any(b => b.Visible.Count > 0) && Totk?.TerrainHost is null && Scene.Effects.Instances.Count == 0)
            return null;

        using var _ = GLHostState.Enter(_gl);
        var request = BuildRequest(camera, deltaSeconds);
        View.AntiAliasing = Settings.Camera.AntiAliasing;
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
        _bakes?.Dispose();
        Pipeline.Dispose();
        _content.Dispose();
    }
}
