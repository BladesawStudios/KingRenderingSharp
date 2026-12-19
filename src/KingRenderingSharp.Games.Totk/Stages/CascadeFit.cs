using System.Numerics;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Games.Totk.Deferred;

namespace KingRenderingSharp.Games.Totk.Stages;

/// <summary>What a shadow cascade is fitted to and what tells whether it has changed: the focus of a view slice, the sun it is drawn under, and its signature.</summary>
internal static class CascadeFit
{
    // How far the sun may move, in degrees, before a cascade is drawn again under the new direction: a cascade's texels are large for the height of what casts into
    // them, so a sun a fraction of a degree off puts a shadow well inside a texel of where it should be, and the finer the cascade the less it can take.
    static readonly float[] SunToleranceDegrees = [0.1f, 0.2f, 0.5f, 1f];

    // The sun the cascade is drawn under: the one it was last drawn under, until the real one has moved past the cascade's tolerance.
    public static Vector3 HeldSun(ShadowCache cache, int cascade, Vector3 sun)
    {
        Vector3 held = cache.CascadeSun[cascade];
        if (held == default)
            return sun;
        float cosine = Vector3.Dot(Vector3.Normalize(held), Vector3.Normalize(sun));
        return cosine < MathF.Cos(SunToleranceDegrees[Math.Min(cascade, SunToleranceDegrees.Length - 1)] * MathF.PI / 180f) ? sun : held;
    }

    public static (int Sun, int Focus, int Terrain, int Runs) SignatureParts(FrameContext frame, int cascade, ShadowFocus focus, Vector3 sun)
    {
        var runs = new HashCode();
        runs.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(frame.Targets));
        foreach (var batch in frame.Instances)
        {
            runs.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(batch));
            foreach (var run in batch.Shadow.Cascade(cascade))
                runs.Add(run);
        }
        return (sun.GetHashCode(), focus.GetHashCode(), (frame.TotkEnvironment().Terrain?.ShadowVersionNear(focus.Center, focus.Radius) ?? 0).GetHashCode(), runs.ToHashCode());
    }

    public static long Combine((int Sun, int Focus, int Terrain, int Runs) parts) =>
        (uint)HashCode.Combine(parts.Sun, parts.Focus, parts.Terrain, parts.Runs) | (1L << 40);

    // A cascade fitted to the slice of the view between the end of the one before it and its own end, as a focus whose light box is the slice's sphere.
    public static ShadowFocus FittedFocus(FrameContext frame, int cascade, IReadOnlyList<float> ends)
    {
        var camera = frame.Setup.Cam;
        float start = cascade == 0 ? MathF.Max(camera.Near, 0.01f) : ends[cascade - 1];
        var sphere = ShadowSlices.Fit(camera, start, MathF.Max(ends[cascade], start + 0.01f));

        // A focus's light box is the cube around its sphere, which is wider than the sphere by the root of three.
        return new ShadowFocus(sphere.Center, sphere.Radius / MathF.Sqrt(3f));
    }
}
