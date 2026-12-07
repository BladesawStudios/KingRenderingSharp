using System.Numerics;
using PtclSharp.Simulation.Runtime;

namespace KingRenderingSharp.Effects;

/// <summary>One playing emitter set, as a host moves and ends it.</summary>
public sealed class EffectInstance
{
    internal EffectInstance(string effect, EmitterSetInstance set)
    {
        Effect = effect;
        Set = set;
    }

    public string Effect { get; }

    public string SetName => Set.Resource.Name;

    internal EmitterSetInstance Set { get; }

    public bool IsAlive => Set.IsAlive;

    public Matrix4x4 Transform
    {
        get => Set.MatrixSrt;
        set => Set.SetMatrix(value);
    }

    /// <summary>Stops emission and lets the particles already out finish.</summary>
    public void Fade() => Set.Fade();
}
