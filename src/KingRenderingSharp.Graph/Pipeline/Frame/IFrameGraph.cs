using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Graphics.Contracts;

namespace KingRenderingSharp.Graph.Pipeline.Frame;

/// <summary>A game's ordered frame, with whatever scene and environment state its stages share.</summary>
internal interface IFrameGraph : IDisposable
{
    void SetScene(IReadOnlyList<LoadedModel> models);

    // Readies what depends on the environment and the sun's height above the horizon, such as a baked sky.
    void PrepareEnvironment(IFrameEnvironment environment, float sunElevation);

    void Run(FrameContext frame);
}
