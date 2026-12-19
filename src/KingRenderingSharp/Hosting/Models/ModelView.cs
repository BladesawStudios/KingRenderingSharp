using System.Numerics;
using KingRenderingSharp.Content.Animation.Posing;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Core.Rom.Games;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Hosting.Views;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.Hosting.Models;

/// <summary>The models of one prepared file of Breath of the Wild or Tears of the Kingdom on their own, drawn into a texture the host gives.</summary>
/// <remarks>
/// Every method needs the GL context current, and the host's GL state is left as it was. A picture is straight-alpha RGBA with a transparent
/// background, its first row the top of the image. A first picture, and one that differs from the last by more than the camera and the pose, takes several frames.
/// It draws through a <see cref="KingRenderer"/> made for the game, so what that renderer shows of a model is what a preview shows.
/// </remarks>
public sealed class ModelView : IDisposable
{
    readonly GpuApi _gl;
    readonly KingRenderer _renderer;
    readonly LayeredRom? _rom;
    readonly ModelViewOptions _options;
    readonly List<ModelPart> _parts = [];
    PictureCopyPass? _copy;
    // What the last picture drawn was of, or null when the next one may differ from it by more than the camera and the pose.
    (int Width, int Height, string? Material, ModelPart? Part, int Hidden, bool Supersample, int Settings)? _settled;

    ModelView(GpuApi gl, KingGame game, string romfs, CacheLayout cache, string model, ModelViewOptions options)
    {
        _gl = gl;
        _options = options;
        _rom = game == KingGame.Totk ? TotkRom.Open(romfs) : null;
        try
        {
            _renderer = new KingRenderer(gl, game, cache, _rom, initialWidth: 8, initialHeight: 8);
            _renderer.Settings.Light.Background = BackgroundMode.Transparent;
            _renderer.Settings.Debug.ShowGrid = false;
            foreach (var (name, loaded) in _renderer.Scene.LoadEachModel(model))
            {
                var actor = new RenderActor { Model = loaded, ModelName = model, Name = name };
                _renderer.Scene.AddActor(actor);
                _parts.Add(new ModelPart(name, actor));
            }
        }
        catch
        {
            _renderer?.Dispose();
            _rom?.Dispose();
            throw;
        }
    }

    /// <summary>Loads what a name was prepared as, for <paramref name="game"/>; <paramref name="options"/> default to the game's own.</summary>
    public static ModelView Open(GpuApi gl, KingGame game, string romfs, CacheLayout cache, string model, ModelViewOptions? options = null) =>
        new(gl, game, romfs, cache, model, options ?? ModelViewOptions.For(game));

    /// <summary>Every model drawn: all those of the file for a file stem, and one for a Stem.Model name.</summary>
    public IReadOnlyList<ModelPart> Parts => _parts;

    /// <summary>The first of the <see cref="Parts"/>' models.</summary>
    public LoadedModel Model => Parts[0].Model;

    /// <summary>The box around every part.</summary>
    public (Vector3 Min, Vector3 Max) Bounds =>
        (Parts.Select(p => p.Bounds.Min).Aggregate(Vector3.Min), Parts.Select(p => p.Bounds.Max).Aggregate(Vector3.Max));

    float BoundsRadius => (Bounds.Max - Bounds.Min).Length() * 0.5f;

    /// <summary>Puts every part in this pose, or as it was prepared for null.</summary>
    public void Pose(ModelPose? pose)
    {
        foreach (ModelPart part in Parts)
            part.Pose(pose);
    }

    // What the settings stood at when the last picture was drawn is part of what it was of: a change of one (the field haze, say) takes a full settling.
    int SettingsVersion => _renderer.Settings.Groups.Sum(g => g.Group.Version) + (_renderer.Settings.Totk?.Version ?? 0) + (_renderer.Settings.Botw?.Version ?? 0);

    /// <summary>What a host can change about how the preview draws; a change takes effect on the next picture.</summary>
    public RenderSettings Settings => _renderer.Settings;

    // Draws at twice the size on each side and averages down, in place of the cheaper edge smoothing.
    public bool Supersample { get; set; }

    /// <summary>Leaves these materials out of every part from now on.</summary>
    public void Hide(IEnumerable<string> materials)
    {
        string[] names = [.. materials];
        foreach (ModelPart part in Parts)
            part.Hide(names);
    }

    /// <summary>A camera framed to the parts, or to one of them, as they sit at the origin of their own space, looking from the front, right and above.</summary>
    public Camera PreviewCamera(ModelPart? part = null)
    {
        (Vector3 min, Vector3 max) = part?.Bounds ?? Bounds;
        Vector3 center = (min + max) * 0.5f;
        float radius = MathF.Max((max - min).Length() * 0.5f, 0.01f);
        return new()
        {
            Target = center, Eye = center + Vector3.Normalize(new Vector3(0.6f, 0.35f, 1f)) * radius * 3.2f,
            FovDegrees = 38f, NearPlane = radius * 0.05f, FarPlane = radius * 20f,
        };
    }

    /// <summary>Draws into an RGBA8 texture of exactly this size, leaving out the hidden materials and, with <paramref name="onlyMaterial"/> or <paramref name="onlyPart"/>, all but that one.</summary>
    public void Draw(Camera camera, int width, int height, uint texture, string? onlyMaterial = null, ModelPart? onlyPart = null)
    {
        FitShadowsToModel();
        var shown = (width, height, onlyMaterial, onlyPart, Parts.Sum(p => p.Version), Supersample, SettingsVersion);
        bool settled = _settled == shown;
        // A picture that fails leaves the view unsettled.
        _settled = null;
        var shapes = Parts.SelectMany(part => part.Model.Shapes.Select(shape => (Part: part, Shape: shape, shape.SwitchedOn))).ToArray();
        try
        {
            foreach (var (part, shape, switchedOn) in shapes)
            {
                shape.Enabled = switchedOn && !part.Hides(shape.Material) && (onlyMaterial is null || shape.Material == onlyMaterial)
                    && (onlyPart is null || part == onlyPart);
            }

            SceneView view = DrawFrames(camera, width, height, settled);
            using var _ = GLHostState.Enter(_gl);
            _copy ??= new PictureCopyPass(_gl);
            _copy.Run(view.Pipeline.Resources, view.OutputTexture, _options.CutSkyByDepth ? view.DepthTexture : null, texture, width, height);
            _settled = shown;
        }
        finally
        {
            foreach (var (_, shape, switchedOn) in shapes)
                shape.Enabled = switchedOn;
        }
    }

    /// <summary>The same picture as bytes, top row first.</summary>
    public unsafe byte[] ReadRgba8(Camera camera, int width, int height, string? onlyMaterial = null, ModelPart? onlyPart = null)
    {
        uint texture = _gl.GenTexture();
        try
        {
            _gl.BindTexture(TextureTarget.Texture2D, texture);
            _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
            _gl.SetSampling(TextureTarget.Texture2D, GLEnum.Linear, GLEnum.ClampToEdge);
            Draw(camera, width, height, texture, onlyMaterial, onlyPart);
            using var _ = GLHostState.Enter(_gl);
            var pixels = new byte[width * height * 4];
            _gl.BindTexture(TextureTarget.Texture2D, texture);
            fixed (byte* p = pixels)
                _gl.GetTexImage(TextureTarget.Texture2D, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            return pixels;
        }
        finally
        {
            _gl.DeleteTexture(texture);
        }
    }

    public void Dispose()
    {
        using (GLHostState.Enter(_gl))
            _copy?.Dispose();
        _renderer.Dispose();
        _rom?.Dispose();
    }

    // Draws as many frames as the picture needs and returns the view holding it.
    SceneView DrawFrames(Camera camera, int width, int height, bool settled)
    {
        _renderer.View.AntiAliasing = Supersample ? AntiAliasingMode.Supersample2x : AntiAliasingMode.Fxaa;

        // The sky bake, shadow cache and exposure probe settle over the first frames; after that a moved camera needs only one.
        for (int i = 0; i < (settled ? 1 : _options.FirstPictureFrames); i++)
            _renderer.Render(camera, width, height, 1f / 60f);
        return _renderer.View;
    }

    // Sets the shadow bias and occlusion radius for the size of the parts, ahead of the picture's own record of what the settings were.
    void FitShadowsToModel()
    {
        if (!_options.FitShadowsToModel)
            return;
        var framing = SceneFramingCalculator.ForModelRadius(BoundsRadius);
        (_renderer.Settings.Shadows.AoRadius, _renderer.Settings.Shadows.Bias) = (framing.AoRadius, framing.ShadowBias);
    }
}
