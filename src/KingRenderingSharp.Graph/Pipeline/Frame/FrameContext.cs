using KingRenderingSharp.Gpu;
using KingRenderingSharp.Content.Graphics.Contracts;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Graph.Pipeline.Targets;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Graph.Pipeline.Frame;

/// <summary>
/// One frame's request and targets, and the two results every game's stages share: <see cref="Setup"/> from the setup stage and
/// <see cref="Shadow"/> from the shadow stage. What a game's own stages hand each other belongs to that game's stages.
/// </summary>
internal sealed class FrameContext(FrameRequest request, RenderTargets targets, ShadowCache shadowCache, GpuTexture? shadowMapOverride)
{
    FrameSetup? _setup;
    ShadowResult? _shadow;

    public FrameRequest Request { get; } = request;

    public RenderTargets Targets { get; } = targets;

    public ShadowCache ShadowCache { get; } = shadowCache;

    public GpuTexture? ShadowMapOverride { get; } = shadowMapOverride;

    public bool SnapshotStages { get; init; }

    public FrameStats Stats { get; } = new();

    public Camera Camera => Request.Camera;

    public CommonSettings Settings => Request.Settings;

    /// <summary>The AO radius of the frame: the scene-derived one when the request has it, the settings' otherwise.</summary>
    public float AoRadius => Request.Framing?.AoRadius ?? Settings.Shadows.AoRadius;

    /// <summary>The shadow bias of the frame, chosen as <see cref="AoRadius"/> is.</summary>
    public float ShadowBias => Request.Framing?.ShadowBias ?? Settings.Shadows.Bias;

    public IFrameEnvironment Environment => Request.Environment;

    public IReadOnlyList<InstanceBatch> Instances { get; } = request.Instances ?? [];

    public FrameSetup Setup
    {
        get => _setup ?? throw new InvalidOperationException("The frame setup stage has not run.");
        set => _setup = value;
    }

    public ShadowResult Shadow
    {
        get => _shadow ?? throw new InvalidOperationException("No shadow stage has run.");
        set => _shadow = value;
    }

    public FrameResult Result => new(Targets.Ldr, Targets.Final, Targets.GBuffer[1], Targets.GBuffer[3], Targets.PreShadow, Targets.PreMisc, Targets.PassId);
}
