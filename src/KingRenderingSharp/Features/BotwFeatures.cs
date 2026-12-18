using KingRenderingSharp.Games.Botw;

namespace KingRenderingSharp.Features;

/// <summary>What only a renderer made for Breath of the Wild has.</summary>
public sealed class BotwFeatures
{
    readonly BotwRuntime _runtime;

    internal BotwFeatures(BotwRuntime runtime) => _runtime = runtime;

    /// <summary>Shows one pre-shading buffer instead of the lit frame, to see what the game's passes produce; negative shows the frame.</summary>
    public int DebugPreShading
    {
        get => _runtime.Environment.DebugPreShading;
        set => _runtime.Environment.DebugPreShading = value;
    }
}
