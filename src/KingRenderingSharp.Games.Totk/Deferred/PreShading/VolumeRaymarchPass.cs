using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Content.Shaders;

namespace KingRenderingSharp.Games.Totk.Deferred.PreShading;

/// <summary>
/// Writes the volume mask's red channel as the game's <c>volume_mask_raymarch</c> does: how much sunlit air lies in front of each pixel, which is what the
/// scatter fog's inscatter is weighed by, so a surface near the camera takes almost none of the sky's colour.
/// </summary>
/// <remarks>The march is <c>agl::fx::VolumeMask</c>'s own settings, which no file of the game's replaces.</remarks>
internal sealed class VolumeRaymarchPass : IDisposable
{
    const int Steps = 256, Downscale = 8;
    const float Start = 1f, End = 25f, LitStep = 2f, ShadowedStep = -1f;

    static readonly string MarchSource = GlslFiles.Load("Totk/Deferred/PreShading/VolumeRaymarch.frag");
    static readonly string ExpandSource = GlslFiles.Load("Totk/Deferred/PreShading/VolumeRaymarchExpand.frag");

    readonly GpuApi _gl;
    readonly uint _march, _expand;
    readonly TargetTextureFactory _textures;
    GpuTexture _mask;

    public VolumeRaymarchPass(GpuApi gl)
    {
        _gl = gl;
        _textures = new TargetTextureFactory(gl);
        _march = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, MarchSource, "volume_raymarch");
        _expand = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, ExpandSource, "volume_raymarch_expand");
    }

    // The cascades are read from the unit the pre-shading passes have them bound at, with their comparing sampler.
    public void Run(GLResourceCache resources, FrameContext frame, ScreenSpaceShadowAndAoPass.CascadeParams cascades)
    {
        var targets = frame.Targets;
        int width = Math.Max(targets.VolumeMask.Width / Downscale, 1), height = Math.Max(targets.VolumeMask.Height / Downscale, 1);
        if (_mask.Width != width || _mask.Height != height)
        {
            _textures.ReleaseOwned();
            _mask = _textures.Color(width, height, InternalFormat.R16f, repeat: false);
        }

        _gl.UseProgram(_march);
        targets.BindColorTarget(_mask);
        _gl.SetInt(_march, "tex_cascades", PreShadingTextures.ShadowCascadeUnit);
        _gl.BindTextureUniform(_march, "tex_depth", 0, targets.LinearDepth.Handle);
        _gl.SetVec2(_march, "uSize", new Vector2(width, height));
        _gl.SetFloat(_march, "uNear", frame.Camera.NearPlane);
        _gl.SetFloat(_march, "uFar", frame.Camera.FarPlane);
        _gl.SetVec2(_march, "uTanHalf", frame.Setup.Cam.TanHalf);
        var viewToShadow = PreShadingCascades.ViewToShadow(frame, cascades, 0f);
        for (int c = 0; c < viewToShadow.Length; c++)
            _gl.SetMat4(_march, $"uViewToShadow[{c}]", viewToShadow[c]);
        _gl.SetVec3(_march, "uSplits", PreShadingCascades.Splits(frame, viewToShadow.Length));
        _gl.SetInt(_march, "uCascades", viewToShadow.Length);
        _gl.Uniform4(_gl.UniformLocation(_march, "uMarch"), Start, End - Start, LitStep, ShadowedStep);
        _gl.SetInt(_march, "uSteps", Steps);
        resources.DrawFullscreenTriangle();

        targets.BindColorTarget(targets.VolumeMask);
        _gl.ColorMask(true, false, false, false);
        _gl.UseProgram(_expand);
        _gl.BindTextureUniform(_expand, "tex_march", 0, _mask.Handle);
        _gl.SetVec2(_expand, "uSize", new Vector2(targets.VolumeMask.Width, targets.VolumeMask.Height));
        resources.DrawFullscreenTriangle();
        _gl.ColorMask(true, true, true, true);
    }

    public void Dispose()
    {
        _textures.ReleaseOwned();
        _gl.ReleaseProgram(_march);
        _gl.ReleaseProgram(_expand);
    }
}
