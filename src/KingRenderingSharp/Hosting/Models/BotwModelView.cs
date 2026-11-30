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

/// <summary>A Breath of the Wild model, drawn with that game's profile and cut out of the flat sky it draws.</summary>
sealed class BotwModelView : ModelView
{
    readonly GpuApi _gl;
    readonly KingContent _content;
    readonly DeferredPipeline _pipeline;
    readonly SceneView _view;
    readonly ExternalTextures _external;
    readonly SharedTextures _shared;
    readonly RenderActor _actor;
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
        var source = _content.OpenModel(model);
        _pipeline = new DeferredPipeline(gl, _content.Stores, 8, 8, new BotwProfile());
        _view = new SceneView(gl, _pipeline);
        _external = new ExternalTextures(gl);
        _shared = new SharedTextures(gl);
        var loader = new ModelLoader(gl, _pipeline.Programs, _external) { SharedTextures = _shared };
        _actor = new RenderActor { Model = loader.Load(source, enableKnownDecompilerCorrections: false), ModelName = model, Name = model };
        _pipeline.SetScene([_actor.Model]);
    }

    private protected override RenderActor Actor => _actor;

    private protected override SceneView DrawFrames(Camera camera, int width, int height, bool settled)
    {
        using var _ = GLHostState.Enter(_gl);
        _view.AntiAliasing = AntiAliasing;
        var framing = SceneFramingCalculator.ForModelRadius(Model.BoundsRadius);
        _actor.ApplyMaterialAnimations();
        // The first picture settles over a few frames; after that a moved camera needs only one.
        for (int i = 0; i < (settled ? 1 : 3); i++)
        {
            var inputs = RenderActor.BuildRenderInputs([_actor], 1f / 60f, ++_frame);
            _view.Render(new FrameRequest(camera, _lighting, _environment, inputs, framing.AoRadius, framing.ShadowBias), width, height);
        }

        return _view;
    }

    private protected override uint? SkyDepth(SceneView view) => view.DepthTexture;

    public override void Dispose()
    {
        base.Dispose();
        using var _ = GLHostState.Enter(_gl);
        _actor.Dispose();
        _view.Dispose();
        _external.Dispose();
        _shared.Dispose();
        _pipeline.Dispose();
        _content.Dispose();
    }
}
