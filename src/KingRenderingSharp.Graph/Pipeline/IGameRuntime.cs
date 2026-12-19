using KingRenderingSharp.Content.Graphics.Contracts;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Graph.Pipeline.Frame;

namespace KingRenderingSharp.Graph.Pipeline;

/// <summary>What a game's emitter sets are played around the camera as, by file and set names.</summary>
internal readonly record struct EffectSurround(string File, IReadOnlyList<string> Sets);

/// <summary>Everything the renderer asks of one game that is not drawing: its profile, the environment it resolves each frame and what plays around the camera.</summary>
/// <remarks>
/// A renderer is made for one game and holds one runtime for its life. The runtime owns the game's own data (palettes, weather, atmosphere bake) and the live settings
/// that data is resolved with, so nothing of one game is named by the code that serves both.
/// </remarks>
internal interface IGameRuntime
{
    IGameProfile Profile { get; }

    /// <summary>Whether models are loaded with the fixes for what the shader decompiler gets wrong; read at each load.</summary>
    bool EnableDecompilerCorrections { get; }

    /// <summary>Does what must happen once the pipeline exists and before any frame: the work that does not depend on the scene.</summary>
    void Prepare(DeferredPipeline pipeline, CommonSettings settings);

    IFrameEnvironment Resolve(CommonSettings settings);

    /// <summary>What to play around the camera this frame, or null for nothing.</summary>
    EffectSurround? Surroundings(CommonSettings settings);
}
