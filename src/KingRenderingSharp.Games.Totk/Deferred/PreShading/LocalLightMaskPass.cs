using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Content.Shaders;

namespace KingRenderingSharp.Games.Totk.Deferred.PreShading;

/// <summary>
/// The first step of the game's <c>preshading_filter</c>: over the characters, it keeps PreShadow's toon edge term only where a local light is brighter
/// than the scene's light pre-pass threshold, and zeroes it everywhere else.
/// </summary>
/// <remarks>
/// <para>
/// The game draws it after the pre-shading passes and before the blur (<c>FUN_710095fbc0</c>): a quad the material-ID depth test keeps to the characters,
/// channel mask blue only, and blend <c>DST_COLOR * src + ZERO * dst</c>. Its program writes 1 where the luminance of <c>cPreLight</c> is above
/// <c>cSceneShadingInfo_mLightPrepassParam</c>, and 0 otherwise.
/// </para>
/// <para>
/// The character resolves read that term as their gate: at 0 they cut the sun at a hard toon edge and draw sketch strokes only where the highlight falls;
/// at 1, under a lamp, they drop the toon edge and stroke every surface that faces the camera.
/// </para>
/// </remarks>
internal sealed class LocalLightMaskPass : IDisposable
{
    public const int MaxPassIds = 64;

    static readonly string FragmentSource = GlslFiles.Load("Totk/Deferred/PreShading/LocalLightMask.frag");

    readonly GpuApi _gl;
    readonly uint _program;

    public LocalLightMaskPass(GpuApi gl)
    {
        _gl = gl;
        _program = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, FragmentSource, "preshading_local_light_mask");
    }

    public unsafe void Run(GLResourceCache resources, RenderTargets targets, IReadOnlySet<int> characterPassIds, float threshold)
    {
        int* allowed = stackalloc int[MaxPassIds];
        for (int id = 0; id < MaxPassIds; id++)
            allowed[id] = characterPassIds.Contains(id) ? 1 : 0;

        targets.BindColorTarget(targets.PreShadow);
        _gl.Disable(EnableCap.DepthTest);
        // The game multiplies; with a source of exactly 0 or 1 over a term in [0, 1], the smaller of the two is the same product.
        _gl.Enable(EnableCap.Blend);
        _gl.BlendEquation(BlendEquationModeEXT.Min);
        _gl.ColorMask(false, false, true, false);

        _gl.UseProgram(_program);
        _gl.BindTextureUniform(_program, "tex_light_prepass", 0, targets.LightPrePassArray.Handle, TextureTarget.Texture2DArray);
        _gl.BindTextureUniform(_program, "tex_pass_id", 1, targets.PassId.Handle);
        _gl.Uniform1(_gl.UniformLocation(_program, "uAllowed"), (uint)MaxPassIds, allowed);
        _gl.SetFloat(_program, "uThreshold", threshold);
        resources.DrawFullscreenTriangle();

        _gl.ColorMask(true, true, true, true);
        _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
        _gl.Disable(EnableCap.Blend);
    }

    public void Dispose() => _gl.ReleaseProgram(_program);
}
