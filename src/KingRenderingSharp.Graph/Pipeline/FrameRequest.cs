using KingRenderingSharp.Content.Graphics.Contracts;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Graph.Pipeline;

/// <summary>Everything needed to render one frame.</summary>
internal sealed record FrameRequest(
    Camera Camera, CommonSettings Settings, IFrameEnvironment Environment, IReadOnlyList<ActorRenderInput> Actors,
    (int ActorIndex, int ShapeIndex)? Highlight = null,
    IReadOnlyList<InstanceBatch>? Instances = null,
    ShadowFocus? ShadowFocus = null,
    IReadOnlyList<ShadowFocus>? ShadowCascades = null,
    IReadOnlyList<float>? ShadowSliceEnds = null)
{
    internal ISceneEffects? Effects { get; init; }

    /// <summary>The ambient occlusion radius and shadow bias derived from the scene's size when <see cref="ShadowSettings.AutoFrame"/> is on, which stand in for the settings' own.</summary>
    internal SceneFraming? Framing { get; init; }
}
