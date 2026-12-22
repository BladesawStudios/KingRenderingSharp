namespace KingRenderingSharp;

public readonly record struct DrawTime(string Label, double Ms, int Count);

public readonly record struct GeometryCounts(long Triangles, long Instances);

// What a host's performance log reads beyond the pass times.
public sealed partial class RendererDiagnostics
{
    // With DetailedTimings on, the costliest models of the last frame.
    public IReadOnlyList<DrawTime> DrawsByModel => [.. _renderer.Pipeline.Timer.LastDetail.Select(d => new DrawTime(d.Label, d.Ms, d.Count))];

    public GeometryCounts GBufferCounts { get { var c = _renderer.Pipeline.GBufferCounts; return new(c.Triangles, c.Instances); } }

    public GeometryCounts ShadowCounts { get { var c = _renderer.Pipeline.ShadowCounts; return new(c.Triangles, c.Instances); } }

    // How often each cascade has been redrawn since the start, out of how many frames, and why: by sun, region, ground and casters.
    public (long Frames, IReadOnlyList<long> Redraws) CascadeRedraws => _renderer.Pipeline.CascadeRedraws;

    public IReadOnlyList<long> CascadeCauses => _renderer.Pipeline.CascadeCauses;

    // The size the frame was rendered at, supersampling included.
    public (int Width, int Height) RenderSize => (_renderer.View.Targets.Width, _renderer.View.Targets.Height);
}
