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

    /// <summary>The effect table's ShaderParam0-3, such as the size of a wind draft.</summary>
    public Vector4 ShaderParams
    {
        get => Set.ShaderParams;
        set => Set.ShaderParams = value;
    }

    /// <summary>The size of the actor the set belongs to, applied to its particles; <see cref="Transform"/> carries it to the set's shape.</summary>
    public Vector3 ParticleScale
    {
        get => Set.ParticleScaleForCalculation;
        set => Set.ParticleScaleForCalculation = value;
    }

    /// <summary>Stops emission and lets the particles already out finish.</summary>
    public void Fade() => Set.Fade();
}
