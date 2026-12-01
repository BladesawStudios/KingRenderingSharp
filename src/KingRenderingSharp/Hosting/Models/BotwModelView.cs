using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Assets.Loading;
using KingRenderingSharp.Content.Assets.Textures;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Games.Botw;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Hosting.Content;
using KingRenderingSharp.Hosting.Views;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.Hosting.Models;

/// <summary>The models of a Breath of the Wild file, drawn with that game's profile and cut out of the flat sky it draws.</summary>
sealed class BotwModelView : ModelView
{
    readonly GpuApi _gl;
    readonly KingContent _content;
    readonly DeferredPipeline _pipeline;
    readonly SceneView _view;
    readonly ExternalTextures _external;
    readonly SharedTextures _shared;
    readonly ModelPart[] _parts;
    readonly LightingContext _lighting = new() { Background = BackgroundMode.Transparent, ShowGrid = false };
    readonly BotwEnvironment _environment = new();
    ulong _frame;

    public BotwModelView(GpuApi gl, CacheLayout cache, string model)
        : base(gl)
    {
        _gl = gl;
        using var _ = GLHostState.Enter(gl);
        _content = new KingContent(cache);
        // The model's pack adds its programs to the shaders, so it is opened before the pipeline asks for them.
        var sources = _content.OpenModels(model);
        _pipeline = new DeferredPipeline(gl, _content.Stores, 8, 8, new BotwProfile());
        _view = new SceneView(gl, _pipeline);
        _external = new ExternalTextures(gl);
        _shared = new SharedTextures(gl);
        var loader = new ModelLoader(gl, _pipeline.Programs, _external) { SharedTextures = _shared };
        _parts = [.. loader.LoadEach(sources, enableKnownDecompilerCorrections: false)
            .Select(m => new ModelPart(m.Name, new RenderActor { Model = m.Model, ModelName = model, Name = m.Name }))];
        _pipeline.SetScene([.. _parts.Select(p => p.Model)]);
    }

    public override IReadOnlyList<ModelPart> Parts => _parts;

    private protected override SceneView DrawFrames(Camera camera, int width, int height, bool settled)
    {
        using var _ = GLHostState.Enter(_gl);
        _view.AntiAliasing = AntiAliasing;
        var framing = SceneFramingCalculator.ForModelRadius(BoundsRadius);
        foreach (ModelPart part in _parts)
            part.Actor.ApplyMaterialAnimations();
        // The first picture settles over a few frames; after that a moved camera needs only one.
        for (int i = 0; i < (settled ? 1 : 3); i++)
        {
            var inputs = RenderActor.BuildRenderInputs(_parts.Select(p => p.Actor), 1f / 60f, ++_frame);
            _view.Render(new FrameRequest(camera, _lighting, _environment, inputs, framing.AoRadius, framing.ShadowBias), width, height);
        }

        return _view;
    }

    private protected override uint? SkyDepth(SceneView view) => view.DepthTexture;

    public override void Dispose()
    {
        base.Dispose();
        using var _ = GLHostState.Enter(_gl);
        foreach (ModelPart part in _parts)
            part.Actor.Dispose();
        _view.Dispose();
        _external.Dispose();
        _shared.Dispose();
        _pipeline.Dispose();
        _content.Dispose();
    }
}
