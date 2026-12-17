using System.Numerics;
using PtclSharp.Simulation.Runtime;

namespace KingRenderingSharp.Effects;

/// <summary>
/// Emitter sets the renderer itself keeps playing around the camera, simulated apart from the host's so that they are full the first
/// time they are seen.
/// </summary>
internal sealed class SurroundingEffects
{
    // Long enough for the outermost sprites to have all been emitted.
    const int WarmUpFrames = 600;

    // A camera that moves farther than this in one frame has cut to another view, whose surroundings are not the ones simulated.
    const float Reach = 20f;

    readonly EffectSystem _system = new();
    Vector3 _at;

    public SurroundingEffects(EffectSystem host) => _system.Primitives = host.Primitives;

    public List<EffectInstance> Instances { get; } = [];

    public IEnumerable<Emitter> Emitters => _system.Sets.SelectMany(set => set.AllEmitters);

    public void Follow(LoadedEffect effect, IReadOnlyList<string> sets, Vector3 at)
    {
        bool start = Instances.Count == 0 || Vector3.Distance(_at, at) > Reach;
        _at = at;
        var transform = Matrix4x4.CreateTranslation(at);
        if (start)
        {
            Clear();
            foreach (string set in sets)
                Instances.Add(new EffectInstance(effect.Pack.Name, _system.CreateEmitterSet(effect.Set(set))));
        }
        foreach (EffectInstance instance in Instances)
            instance.Transform = transform;
        if (start)
            Advance(WarmUpFrames);
    }

    public void Advance(int frames)
    {
        if (Instances.Count == 0)
            return;
        for (int i = 0; i < frames; i++)
            _system.Calculate(1f);
    }

    public void Clear()
    {
        Instances.Clear();
        _system.KillAll();
    }
}
