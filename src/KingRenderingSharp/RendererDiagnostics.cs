using System.Numerics;
using KingRenderingSharp.Hosting.Views;

namespace KingRenderingSharp;

/// <summary>One pass of a frame and the milliseconds it took.</summary>
public readonly record struct PassTime(string Pass, double Ms);

/// <summary>What a frame drew: the draw calls and the state changes between them.</summary>
public readonly record struct DrawStatistics(long Calls, long Commands, long TextureBinds, long ProgramSwitches);

/// <summary>Looks into a renderer's last frame for a tool that inspects it: the buffers, the timings and the draw counts. Nothing here changes how a frame looks except <see cref="Mode"/>.</summary>
public sealed partial class RendererDiagnostics
{
    readonly KingRenderer _renderer;

    internal RendererDiagnostics(KingRenderer renderer) => _renderer = renderer;

    SceneView View => _renderer.View;

    /// <summary>Which buffer of the frame the output shows; <see cref="SceneViewMode.Final"/> is the picture.</summary>
    public SceneViewMode Mode { get => View.Mode; set => View.Mode = value; }

    /// <summary>The resolve pass shown when the mode is one that shows a pass.</summary>
    public int ResolvePassIndex { get => View.ResolvePassIndex; set => View.ResolvePassIndex = value; }

    /// <summary>Whether a frame keeps what <see cref="ProbeCentre"/> and <see cref="ProbeHdr"/> read; a probe reads nothing while it is off.</summary>
    public bool ProbeEnabled { get => View.ProbeEnabled; set => View.ProbeEnabled = value; }

    /// <summary>Whether the last frame drew the gloom.</summary>
    public bool GloomComposed => _renderer.Pipeline.GloomComposed;

    /// <summary>The draw counts of the last frame's actors.</summary>
    public DrawStatistics Draws { get { var d = _renderer.Pipeline.DrawCounts; return new(d.Calls, d.Commands, d.TextureBinds, d.ProgramSwitches); } }

    /// <summary>Whether the timer also records the finer steps inside a pass; costs a little per frame.</summary>
    public bool DetailedTimings { get => _renderer.Pipeline.Timer.Detailed; set => _renderer.Pipeline.Timer.Detailed = value; }

    /// <summary>The GPU time of each pass of the last frame, in the order they ran.</summary>
    public IReadOnlyList<PassTime> GpuPasses => [.. _renderer.Pipeline.Timer.Last.Select(p => new PassTime(p.Pass, p.Ms))];

    /// <summary>The CPU time spent submitting each pass of the last frame.</summary>
    public IReadOnlyList<PassTime> CpuPasses => [.. _renderer.Pipeline.Timer.LastCpu.Select(p => new PassTime(p.Pass, p.Ms))];

    /// <summary>The GPU time of the whole last frame.</summary>
    public double GpuTotalMs => _renderer.Pipeline.Timer.LastTotalMs;

    /// <summary>The output as 8-bit RGBA rows, top row first.</summary>
    public byte[] ReadOutputRgba8() => View.ReadOutputRgba8();

    /// <summary>The scene before it is turned into a picture, as float RGBA, or null when the last frame did not keep it.</summary>
    public float[]? ReadHdr(out int width, out int height) => View.ReadHdrRgba(out width, out height);

    /// <summary>One of the geometry buffers of the last frame as 8-bit RGBA; the material id is in the red channel of buffer 0.</summary>
    public byte[] ReadGBuffer(int index)
    {
        var targets = View.Targets;
        return targets.ReadPixelsRgba8(targets.GBuffer[index]);
    }

    /// <summary>A description of what the middle of the last frame holds, for reading a value that would otherwise need a capture.</summary>
    public string ProbeCentre() => View.ProbeCentre();

    /// <summary>The scene's value at a point of the last frame, with (0, 0) at the top left, or null when nothing was kept.</summary>
    public Vector4? ProbeHdr(Vector2 uvTopLeft) => View.ProbeHdr(uvTopLeft);
}
