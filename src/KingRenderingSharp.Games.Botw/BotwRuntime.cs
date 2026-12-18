using KingRenderingSharp.Content.Graphics.Contracts;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Graph.Pipeline.Frame;

namespace KingRenderingSharp.Games.Botw;

/// <summary>Breath of the Wild as a renderer runs it: the profile and the fixed daylight its environment gives, until the game's own sky and weather data are read.</summary>
internal sealed class BotwRuntime : IGameRuntime
{
    public BotwEnvironment Environment { get; } = new();

    public IGameProfile Profile { get; } = new BotwProfile();

    // The decompiler's fixes were written against Tears of the Kingdom's shaders.
    public bool EnableDecompilerCorrections => false;

    public void Prepare(DeferredPipeline pipeline, LightingContext lighting)
    {
    }

    public IFrameEnvironment Resolve(LightingContext lighting) => Environment;

    public EffectSurround? Surroundings(LightingContext lighting) => null;
}
