using System.Numerics;
using KingRenderingSharp.Content.Animation.Posing;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Rendering.Cameras;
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
/// </remarks>
public abstract class ModelView : IDisposable
{
    readonly GpuApi _gl;
    PictureCopyPass? _copy;
    // What the last picture drawn was of, or null when the next one may differ from it by more than the camera and the pose.
    (int Width, int Height, string? Material, ModelPart? Part, int Hidden, bool Supersample, bool FieldHaze)? _settled;

    private protected ModelView(GpuApi gl) => _gl = gl;

    /// <summary>Loads what a name was prepared as; <paramref name="game"/> is "botw" for Breath of the Wild and otherwise Tears of the Kingdom.</summary>
    public static ModelView Open(GpuApi gl, string game, string romfs, CacheLayout cache, string model) =>
        game == "botw" ? new BotwModelView(gl, cache, model) : new TotkModelView(gl, romfs, cache, model);

    /// <summary>Every model drawn: all those of the file for a file stem, and one for a Stem.Model name.</summary>
    public abstract IReadOnlyList<ModelPart> Parts { get; }

    /// <summary>The first of the <see cref="Parts"/>' models.</summary>
    public LoadedModel Model => Parts[0].Model;

    /// <summary>The box around every part.</summary>
    public (Vector3 Min, Vector3 Max) Bounds =>
        (Parts.Select(p => p.Bounds.Min).Aggregate(Vector3.Min), Parts.Select(p => p.Bounds.Max).Aggregate(Vector3.Max));

    private protected float BoundsRadius => (Bounds.Max - Bounds.Min).Length() * 0.5f;

    /// <summary>Puts every part in this pose, or as it was prepared for null.</summary>
    public void Pose(ModelPose? pose)
    {
        foreach (ModelPart part in Parts)
            part.Pose(pose);
    }

    // Draws at twice the size on each side and averages down, in place of the cheaper edge smoothing.
    public bool Supersample { get; set; }

    // Tears of the Kingdom's veil of outdoor haze; Breath of the Wild has none.
    public bool FieldHaze { get; set; } = true;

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
        var shown = (width, height, onlyMaterial, onlyPart, Parts.Sum(p => p.Version), Supersample, FieldHaze);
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
            _copy.Run(view.Pipeline.Resources, view.OutputTexture, SkyDepth(view), texture, width, height);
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

    public virtual void Dispose()
    {
        using var _ = GLHostState.Enter(_gl);
        _copy?.Dispose();
    }

    // Draws as many frames as the picture needs and returns the view holding it.
    private protected abstract SceneView DrawFrames(Camera camera, int width, int height, bool settled);

    // The depth to cut the sky out by, for a game that draws one; null when the view's own alpha is the coverage.
    private protected virtual uint? SkyDepth(SceneView view) => null;

    private protected AntiAliasingMode AntiAliasing => Supersample ? AntiAliasingMode.Supersample2x : AntiAliasingMode.Fxaa;
}
