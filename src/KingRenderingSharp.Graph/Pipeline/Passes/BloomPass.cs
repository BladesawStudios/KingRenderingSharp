using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Content.Shaders;

namespace KingRenderingSharp.Graph.Pipeline.Passes;

/// <summary>
/// agl's bloom: a bright mask, four halved and blurred levels, and a sum from the smallest level up, each enlarged into the next. It feeds the game's
/// own <c>agl_hdr_compose</c> through its <c>cBloom</c> sampler.
/// </summary>
internal sealed class BloomPass : IDisposable
{
    public static readonly Vector4[] LevelColors =
    [
        new(1f, 1f, 1f, 0.50f),
        new(1f, 1f, 1f, 1.00f),
        new(1f, 0.48f, 0.30f, 1.00f),
        new(1f, 0.48f, 0.30f, 0.00f),
    ];
    public static readonly Vector3 ComposeColor = new(1.0f, 0.935f, 0.833f);
    // Rec. 601 luma, as agl weighs the threshold; the width is master_field.baglblm's.
    static readonly Vector3 Balance = new(0.298912f, 0.586611f, 0.114478f);
    const float ThresholdWidth = 0.1f;

    static readonly string BrightFragmentSource = GlslFiles.Load("Pipeline/Bloom/Bright.frag");
    static readonly string BlurFragmentSource = GlslFiles.Load("Pipeline/Bloom/Blur.frag");
    static readonly string ComposeFragmentSource = GlslFiles.Load("Pipeline/Bloom/Compose.frag");

    readonly GpuApi _gl;
    readonly uint _brightProgram, _blurProgram, _composeProgram;

    public BloomPass(GpuApi gl)
    {
        _gl = gl;
        _brightProgram = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, BrightFragmentSource, "bloom_bright");
        _blurProgram = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, BlurFragmentSource, "bloom_blur");
        _composeProgram = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, ComposeFragmentSource, "bloom_compose");
    }

    public void Run(GLResourceCache resources, RenderTargets targets, GpuTexture hdrSource, float threshold, float clamp, float intensity)
    {
        _gl.Disable(EnableCap.DepthTest);

        targets.BindColorTarget(targets.BloomMask);
        DrawBright(resources, hdrSource, threshold, clamp);

        var source = targets.BloomMask;
        for (int i = 0; i < RenderTargets.BloomLevelCount; i++)
        {
            var level = targets.BloomLevels[i];
            targets.BindColorTarget(level);
            // With no step the blur is a copy, and the filtered fetch averages the four texels each one covers.
            DrawBlur(resources, source, Vector2.Zero);
            BlurLevel(resources, targets, level, targets.BloomTmp[i]);
            source = level;
        }

        Compose(resources, targets, intensity);
    }

    public void Dispose()
    {
        _gl.ReleaseProgram(_brightProgram);
        _gl.ReleaseProgram(_blurProgram);
        _gl.ReleaseProgram(_composeProgram);
    }

    void DrawBright(GLResourceCache resources, GpuTexture source, float threshold, float clamp)
    {
        _gl.UseProgram(_brightProgram);
        _gl.SetVec3(_brightProgram, "uBalance", Balance);
        _gl.SetFloat(_brightProgram, "uThreshold", threshold);
        _gl.SetFloat(_brightProgram, "uWidth", ThresholdWidth);
        _gl.SetFloat(_brightProgram, "uClamp", clamp);
        _gl.BindTextureUniform(_brightProgram, "t", 0, source.Handle);
        resources.DrawFullscreenTriangle();
    }

    void DrawBlur(GLResourceCache resources, GpuTexture source, Vector2 step)
    {
        _gl.UseProgram(_blurProgram);
        _gl.BindTextureUniform(_blurProgram, "t", 0, source.Handle);
        _gl.SetVec2(_blurProgram, "uStep", step);
        resources.DrawFullscreenTriangle();
    }

    // Horizontal into the scratch target, then vertical back into the level.
    void BlurLevel(GLResourceCache resources, RenderTargets targets, GpuTexture level, GpuTexture scratch)
    {
        targets.BindColorTarget(scratch);
        DrawBlur(resources, level, new Vector2(1f / level.Width, 0f));
        targets.BindColorTarget(level);
        DrawBlur(resources, scratch, new Vector2(0f, 1f / level.Height));
    }

    void Compose(GLResourceCache resources, RenderTargets targets, float intensity)
    {
        int last = RenderTargets.BloomLevelCount - 1;
        var (coarse, coarseColor) = (targets.BloomLevels[last], Weighted(LevelColors[last]));
        for (int i = last - 1; i >= 0; i--)
        {
            DrawSum(resources, targets, targets.BloomTmp[i], targets.BloomLevels[i], Weighted(LevelColors[i]), coarse, coarseColor);
            (coarse, coarseColor) = (targets.BloomTmp[i], Vector3.One);
        }
        DrawSum(resources, targets, targets.Bloom, coarse, ComposeColor * intensity, coarse, Vector3.Zero);
    }

    static Vector3 Weighted(Vector4 color) => new Vector3(color.X, color.Y, color.Z) * color.W;

    void DrawSum(GLResourceCache resources, RenderTargets targets, GpuTexture output, GpuTexture fine, Vector3 fineColor, GpuTexture coarse, Vector3 coarseColor)
    {
        targets.BindColorTarget(output);
        _gl.UseProgram(_composeProgram);
        _gl.BindTextureUniform(_composeProgram, "uFine", 0, fine.Handle);
        _gl.BindTextureUniform(_composeProgram, "uCoarse", 1, coarse.Handle);
        _gl.SetVec3(_composeProgram, "uFineColor", fineColor);
        _gl.SetVec3(_composeProgram, "uCoarseColor", coarseColor);
        resources.DrawFullscreenTriangle();
    }
}
