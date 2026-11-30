using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Core.Rom.Games;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Hosting.Views;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.Hosting.Models;

/// <summary>A Tears of the Kingdom model drawn by the full renderer.</summary>
sealed class TotkModelView : ModelView
{
    readonly LayeredRom _rom;
    readonly KingRenderer _renderer;
    readonly RenderActor _actor;

    public TotkModelView(GpuApi gl, string romfs, CacheLayout cache, string model)
        : base(gl)
    {
        _rom = TotkRom.Open(romfs);
        try
        {
            _renderer = new KingRenderer(gl, cache, _rom, initialWidth: 8, initialHeight: 8);
            _renderer.Lighting.Background = BackgroundMode.Transparent;
            _renderer.Lighting.ShowGrid = false;
            _actor = _renderer.AddActor(model);
        }
        catch
        {
            _renderer?.Dispose();
            _rom.Dispose();
            throw;
        }
    }

    private protected override RenderActor Actor => _actor;

    private protected override SceneView DrawFrames(Camera camera, int width, int height, bool settled)
    {
        _renderer.View.AntiAliasing = AntiAliasing;
        _renderer.Totk.UseFieldHaze = FieldHaze;
        // The sky bake, shadow cache and exposure probe settle over the first frames; after that a moved camera needs only one.
        for (int i = 0; i < (settled ? 1 : 4); i++)
            _renderer.Render(camera, width, height, 1f / 60f);
        return _renderer.View;
    }

    public override void Dispose()
    {
        base.Dispose();
        _renderer.Dispose();
        _rom.Dispose();
    }
}
