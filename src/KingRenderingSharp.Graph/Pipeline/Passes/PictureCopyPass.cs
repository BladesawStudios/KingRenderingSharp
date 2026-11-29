using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Content.Shaders;

namespace KingRenderingSharp.Graph.Pipeline.Passes;

/// <summary>Copies a view's output into a texture top row first, optionally cutting a flat sky out of it by the depth the view drew.</summary>
internal sealed class PictureCopyPass : IDisposable
{
    static readonly string FragmentSource = GlslFiles.Load("Pipeline/PictureCopy/Main.frag");

    readonly GpuApi _gl;
    readonly uint _program, _framebuffer;

    public PictureCopyPass(GpuApi gl)
    {
        _gl = gl;
        _program = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, FragmentSource, "picture_copy");
        _framebuffer = gl.GenFramebuffer();
    }

    // The framebuffer is left bound with the target attached, so the caller can read the copy back from it.
    public void Run(GLResourceCache resources, uint source, uint? skyDepth, uint target, int width, int height)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, target, 0);
        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        _gl.UseProgram(_program);
        _gl.BindTextureUniform(_program, "t", 0, source);
        _gl.BindTextureUniform(_program, "tDepth", 1, skyDepth ?? source);
        _gl.SetInt(_program, "uCutSky", skyDepth is null ? 0 : 1);
        resources.DrawFullscreenTriangle();
    }

    public void Dispose()
    {
        _gl.DeleteFramebuffer(_framebuffer);
        _gl.ReleaseProgram(_program);
    }
}
