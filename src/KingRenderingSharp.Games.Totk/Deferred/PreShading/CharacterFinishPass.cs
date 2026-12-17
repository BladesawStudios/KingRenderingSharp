using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Content.Shaders;

namespace KingRenderingSharp.Games.Totk.Deferred.PreShading;

/// <summary>
/// Finishes the characters' PreShadow: draws their light and shade line from the surface's angle to the sun, and drops the toon edge where the background
/// is within its reach.
/// </summary>
/// <remarks>
/// Neither is in the game's programs. A shadow map draws a character's own terminator along its texel grid, a saw tooth where the light grazes, and the
/// edge term's one small depth tap makes a dashed line along a thin outline.
/// </remarks>
internal sealed class CharacterFinishPass : IDisposable
{
    static readonly string FragmentSource = GlslFiles.Load("Totk/Deferred/PreShading/CharacterFinish.frag");

    readonly GpuApi _gl;
    readonly uint _program;

    public CharacterFinishPass(GpuApi gl)
    {
        _gl = gl;
        _program = GLProgramBuilder.Build(gl, FullscreenShaders.Vertex450, FragmentSource, "preshading_character_finish");
    }

    public void Run(GLResourceCache resources, FrameContext frame)
    {
        var targets = frame.Targets;
        targets.BindColorTarget(targets.PreShadow);
        _gl.Disable(EnableCap.DepthTest);
        _gl.UseProgram(_program);
        _gl.BindTextureUniform(_program, "tex_depth", 0, targets.LinearDepth.Handle);
        _gl.BindTextureUniform(_program, "tex_depth_half", 1, targets.LinearDepthHalf.Handle);
        _gl.BindTextureUniform(_program, "tex_material_id", 2, targets.GBuffer[0].Handle);
        _gl.BindTextureUniform(_program, "tex_gnrm", 3, targets.GBuffer[3].Handle);
        _gl.SetMat4(_program, "uViewInv", frame.Setup.Cam.ViewInv);
        _gl.SetVec3(_program, "uSunWorld", frame.Setup.SunWorld);
        _gl.SetFloat(_program, "uNear", frame.Camera.NearPlane);
        _gl.SetFloat(_program, "uFar", frame.Camera.FarPlane);

        // The terminator only ever takes light away, from the two channels that hold the sun's visibility.
        _gl.Enable(EnableCap.Blend);
        _gl.BlendEquation(BlendEquationModeEXT.Min);
        _gl.ColorMask(true, false, false, true);
        _gl.SetInt(_program, "uEdge", 0);
        resources.DrawFullscreenTriangle();
        _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
        _gl.Disable(EnableCap.Blend);

        _gl.ColorMask(false, false, true, false);
        _gl.SetInt(_program, "uEdge", 1);
        resources.DrawFullscreenTriangle();
        _gl.ColorMask(true, true, true, true);
    }

    public void Dispose() => _gl.ReleaseProgram(_program);
}
