using System.Numerics;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Content.Graphics.Ubos;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Debug;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Passes;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Games.Totk.Deferred;

namespace KingRenderingSharp.Games.Totk.Stages;

internal sealed partial class ShadowStage
{
    // What the frame decided about each cascade before drawing any: its focus, light, signature and the parts the signature was made of.
    sealed record CascadePlan(
        int Fitted,
        ShadowFocus[] Cascades,
        ShadowPass.LightMatrices[] Lights,
        long[] Signatures,
        Vector3[] Suns,
        (int Sun, int Focus, int Terrain, int Runs)[] Parts,
        int Oldest);

    // The placed actors that move, with their sizes and a signature of what they are doing.
    sealed record MoverSet(List<ActorDrawGroup> Groups, bool Any, float[] Sizes, long Signature);

    ScreenSpaceShadowAndAoPass.CascadeParams RenderCascades(FrameContext frame, IReadOnlyList<ShadowFocus> regions)
    {
        var cache = frame.ShadowCache;
        var targets = frame.Targets;
        targets.SetCascadeSize(Math.Clamp(frame.Settings.Shadows.Resolution, MinCascadeSize, MaxCascadeSize));
        int count = Math.Min(regions.Count, RenderTargets.MaxCascades);
        cache.FrameCount++;
        ResetForNewTargets(cache, targets);

        var plan = PlanCascades(frame, regions, count, frame.Request.ShadowSliceEnds ?? []);
        // What moves is drawn over a copy of the cascade's unmoving casters every frame, so a walking creature never makes a cascade redraw its whole map.
        var movers = FindMovers(frame);

        var viewProj = new Matrix4x4[count];
        var texelWorld = new float[count];
        var bias = new float[count];
        var invRange = new float[count];
        bool drew = false;
        for (int c = 0; c < count; c++)
        {
            bool live = c < plan.Fitted;
            drew |= live ? DrawLiveCascade(frame, plan, c, movers) : DrawHeldCascade(frame, plan, c, movers);
            var focus = plan.Cascades[c];
            float lightRadius = (focus.Max - focus.Min).Length() * 0.5f + 1e-4f;
            cache.CascadeRadius[c] = focus.Radius;
            cache.CascadeSliceEnd[c] = live ? frame.Request.ShadowSliceEnds![c] : 0f;
            viewProj[c] = cache.CascadeLight[c].ViewProj;
            texelWorld[c] = 2f * lightRadius / targets.CascadeSize;

            // The request's bias is a fixed distance that suits only the finest cascade, since wider cascades have larger texels and shadow themselves.
            // So no cascade gets less than a little over one of its own texels.
            float biasMetres = MathF.Max(frame.ShadowBias, CascadeBiasTexels * texelWorld[c]);
            bias[c] = biasMetres / (lightRadius * 5f - 0.01f);
            invRange[c] = 1f / (lightRadius * 5f - 0.01f);
        }

        if (drew)
        {
            GLDiagnostics.CheckPass(services.Gl, "shadow cascades");
            frame.Stats.Shadow = services.Drawer.TakeCounts();
            Resources.BindCamera(FrameUniformKeys.SceneCamera);
        }
        return new ScreenSpaceShadowAndAoPass.CascadeParams(targets.ShadowCascades.Handle, viewProj, texelWorld, bias, invRange, targets.CascadeSize);
    }

    // New targets hold no cascades, so every one of them has to be drawn.
    static void ResetForNewTargets(ShadowCache cache, RenderTargets targets)
    {
        int targetsId = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(targets);
        if (cache.TargetsId == targetsId && cache.CascadeSize == targets.CascadeSize)
            return;
        Array.Clear(cache.CascadeSignature);
        Array.Clear(cache.CascadeHasActors);
        cache.TargetsId = targetsId;
        cache.CascadeSize = targets.CascadeSize;
    }

    // The first cascades are fitted to slices of the view and drawn afresh every frame; the last is a region kept between frames.
    // Of the kept cascades that changed, only the one waiting longest is redrawn in a frame, since redrawing all of them costs tens of milliseconds.
    CascadePlan PlanCascades(FrameContext frame, IReadOnlyList<ShadowFocus> regions, int count, IReadOnlyList<float> sliceEnds)
    {
        var cache = frame.ShadowCache;
        var targets = frame.Targets;
        int fitted = Math.Min(sliceEnds.Count, count - 1);
        var cascades = new ShadowFocus[count];
        for (int c = 0; c < count; c++)
            cascades[c] = c < fitted ? CascadeFit.FittedFocus(frame, c, sliceEnds) : regions[c];

        var lights = new ShadowPass.LightMatrices[count];
        var signatures = new long[count];
        var suns = new Vector3[count];
        var parts = new (int Sun, int Focus, int Terrain, int Runs)[count];
        int oldest = -1;
        bool exact = frame.Settings.Shadows.Exact;
        using var zone = Probe.Zone("Shadow.Plan");
        for (int c = 0; c < count; c++)
        {
            var focus = cascades[c];
            var (lo, hi) = (focus.Min, focus.Max);
            bool live = c < fitted;
            suns[c] = live || exact ? frame.Setup.SunWorld : CascadeFit.HeldSun(cache, c, frame.Setup.SunWorld);
            lights[c] = ShadowPass.BuildLightMatrices(lo, hi, suns[c], targets.CascadeSize);
            var light = lights[c];
            var right = new Vector3(light.View.M11, light.View.M21, light.View.M31);
            var up = new Vector3(light.View.M12, light.View.M22, light.View.M32);
            foreach (var batch in frame.Instances)
                batch.Shadow.UpdateCascade(c, focus, right, up, (hi - lo).Length() * 0.5f + 1e-4f);

            // A fitted cascade follows the camera, so what it is fitted to is its light matrices, which only change once it has moved a whole texel.
            parts[c] = CascadeFit.SignatureParts(frame, c, focus, suns[c]);
            if (live)
            {
                signatures[c] = CascadeFit.Combine(parts[c] with { Focus = light.ViewProj.GetHashCode() });
                continue;
            }

            signatures[c] = CascadeFit.Combine(parts[c]);
            if (cache.CascadeSignature[c] != signatures[c] && cache.CascadeSignature[c] != 0 && (oldest < 0 || cache.CascadeDrawnAt[c] < cache.CascadeDrawnAt[oldest]))
                oldest = c;
        }
        return new CascadePlan(fitted, cascades, lights, signatures, suns, parts, oldest);
    }

    MoverSet FindMovers(FrameContext frame)
    {
        var request = frame.Request;
        var groups = ActorGroups(frame);
        // Actors stand first in the casting groups, in the request's order.
        var sizes = request.Actors.Select(ShadowSignatures.ActorBounds).Select(b => (b.Hi - b.Lo).Length() * 0.5f).ToArray();
        long signature = (uint)HashCode.Combine(ShadowSignatures.ActorSignature(request.Actors), groups.Sum(g => g.Shapes.Count), frame.Settings.Shadows.SlopeOffset);
        return new MoverSet(groups, groups.Any(g => g.Shapes.Count > 0), sizes, signature);
    }

    // The static casters are redrawn only when the cascade has moved by a texel, and the movers go over a copy of them. Returns whether anything was drawn.
    bool DrawLiveCascade(FrameContext frame, CascadePlan plan, int c, MoverSet movers)
    {
        var cache = frame.ShadowCache;
        var targets = frame.Targets;
        bool stale = cache.CascadeSignature[c] != plan.Signatures[c];
        if (stale)
        {
            DrawCascade(frame, c, plan.Cascades[c], plan.Lights[c]);
            cache.CascadeSignature[c] = plan.Signatures[c];
        }
        bool moversChanged = cache.CascadeMovers[c] != movers.Signature;
        if (stale || moversChanged)
        {
            using (Probe.Zone("Shadow.CopyStatic"))
                targets.CopyStaticShadowCascade(c);
            if (movers.Any)
                DrawMovers(frame, c, plan.Lights[c], Seen(movers.Groups, movers.Sizes, plan.Cascades[c], targets.CascadeSize));
            cache.CascadeMovers[c] = movers.Signature;
        }
        cache.CascadeLight[c] = plan.Lights[c];
        cache.CascadeHasActors[c] = movers.Any;
        return stale || moversChanged;
    }

    // A kept cascade is redrawn when it is the one chosen, or has never been drawn; the movers go over a copy of it whenever they, or the ones last drawn, exist.
    bool DrawHeldCascade(FrameContext frame, CascadePlan plan, int c, MoverSet movers)
    {
        var cache = frame.ShadowCache;
        var targets = frame.Targets;
        bool exact = frame.Settings.Shadows.Exact;
        bool redrawn = cache.CascadeSignature[c] == 0 || c == plan.Oldest || (exact && cache.CascadeSignature[c] != plan.Signatures[c]);
        bool drew = false;
        if (redrawn)
        {
            if (cache.CascadeSignature[c] != 0)
                CountRedrawCauses(cache, c, plan.Parts[c]);
            cache.CascadeParts[c] = plan.Parts[c];
            cache.CascadeSun[c] = plan.Suns[c];
            DrawCascade(frame, c, plan.Cascades[c], plan.Lights[c]);
            cache.CascadeSignature[c] = plan.Signatures[c];
            cache.CascadeLight[c] = plan.Lights[c];
            cache.CascadeDrawnAt[c] = cache.FrameCount;
            cache.CascadeRedraws[c]++;
            drew = true;
        }
        if (redrawn || movers.Any || cache.CascadeHasActors[c])
        {
            using (Probe.Zone("Shadow.CopyStatic"))
                targets.CopyStaticShadowCascade(c);
            if (movers.Any)
                DrawMovers(frame, c, cache.CascadeLight[c], Seen(movers.Groups, movers.Sizes, plan.Cascades[c], targets.CascadeSize));
            cache.CascadeHasActors[c] = movers.Any;
            drew = true;
        }
        return drew;
    }

    static void CountRedrawCauses(ShadowCache cache, int c, (int Sun, int Focus, int Terrain, int Runs) now)
    {
        var was = cache.CascadeParts[c];
        if (was.Sun != now.Sun) cache.CascadeCauses[0]++;
        if (was.Focus != now.Focus) cache.CascadeCauses[1]++;
        if (was.Terrain != now.Terrain) cache.CascadeCauses[2]++;
        if (was.Runs != now.Runs) cache.CascadeCauses[3]++;
    }

    // Zone names for a profiler, made once: a name built per draw would allocate every frame.
    static readonly string[] CascadeZones = [.. Enumerable.Range(0, RenderTargets.MaxCascades).Select(c => $"Shadow.Cascade{c}")];
    static readonly string[] MoverZones = [.. Enumerable.Range(0, RenderTargets.MaxCascades).Select(c => $"Shadow.Movers{c}")];

    // The sides a cascade may be set to, in texels.
    const int MinCascadeSize = 512, MaxCascadeSize = 4096;

    // Draws what does not move into the cascade's array of unmoving casters, which what moves is laid over a copy of.
    void DrawCascade(FrameContext frame, int cascade, ShadowFocus focus, ShadowPass.LightMatrices light)
    {
        using var zone = Probe.Zone(CascadeZones[Math.Min(cascade, CascadeZones.Length - 1)]);
        Resources.Bind(services.Profile.Camera(FrameUniformKeys.LightCamera, frame.Setup.Cam.ForLight(light.View, light.Proj)));

        var groups = new List<ActorDrawGroup>();
        foreach (var batch in frame.Instances.Where(b => b.Shadow.Cascade(cascade).Count > 0))
            groups.Add(ActorDrawGroup.ForBatch(services.Profile, batch, CastingShapes(batch), shadowRuns: true, cascade: cascade));

        // Depth is clamped, not clipped, so a caster nearer the sun than the cascade's near plane (a mountain, with a low sun) still shadows it.
        var gl = services.Gl;
        gl.Enable(EnableCap.DepthClamp);

        // The game offsets depth by the slope of the surface to the light, which a flat bias cannot stand in for: without it, grazing surfaces shadow themselves along the terminator.
        // TODO: the game's own offset for its cascades is not known, so the slope-scaled part is a setting, left at zero until a value is fitted.
        float slope = frame.Settings.Shadows.SlopeOffset;
        gl.Enable(EnableCap.PolygonOffsetFill);
        gl.PolygonOffset(slope, slope > 0f ? ConstantOffset : 0f);
        using (Probe.Zone("Shadow.Actors"))
        {
            frame.Targets.BindShadowCascadeTarget(cascade, statics: true);
            _shadow.Run(Resources, groups, services.Drawer);
        }

        if (frame.TotkEnvironment().Terrain is { } host && terrain.Available)
            using (Probe.Zone("Shadow.Terrain"))
                terrain.DrawShadow(host, cascade, frame.Camera, focus, light, frame.Setup.Cam);
        gl.Disable(EnableCap.PolygonOffsetFill);
        gl.Disable(EnableCap.DepthClamp);
    }

    // The placed actors that move, drawn into a cascade over the copy of what it keeps, under the light matrices that copy was drawn with.
    void DrawMovers(FrameContext frame, int cascade, ShadowPass.LightMatrices light, List<ActorDrawGroup> movers)
    {
        using var zone = Probe.Zone(MoverZones[Math.Min(cascade, MoverZones.Length - 1)]);
        Resources.Bind(services.Profile.Camera(FrameUniformKeys.LightCamera, frame.Setup.Cam.ForLight(light.View, light.Proj)));
        var gl = services.Gl;
        gl.Enable(EnableCap.DepthClamp);
        float slope = frame.Settings.Shadows.SlopeOffset;
        gl.Enable(EnableCap.PolygonOffsetFill);
        gl.PolygonOffset(slope, slope > 0f ? ConstantOffset : 0f);
        frame.Targets.BindShadowCascadeTarget(cascade);
        _shadow.Run(Resources, movers, services.Drawer, clear: false);
        gl.Disable(EnableCap.PolygonOffsetFill);
        gl.Disable(EnableCap.DepthClamp);
    }

    // The movers large enough to show in a cascade: one only a texel or two across casts nothing that can be made out, and is not drawn into it.
    static List<ActorDrawGroup> Seen(List<ActorDrawGroup> movers, float[] sizes, ShadowFocus focus, int cascadeSize)
    {
        float texel = (focus.Max - focus.Min).Length() / cascadeSize;
        return movers.Where((_, i) => sizes[i] >= SmallestMoverTexels * texel).ToList();
    }
}
