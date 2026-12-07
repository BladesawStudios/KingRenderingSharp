using KingRenderingSharp.Effects.Cache;
using PtclSharp;
using PtclSharp.Rendering.Assets;
using PtclSharp.Simulation.Resources;

namespace KingRenderingSharp.Effects;

/// <summary>One effect pack in use: its emitter sets for the simulation and, once drawn, its assets on the card.</summary>
internal sealed class LoadedEffect : IDisposable
{
    readonly VfxbFile _vfxb;
    readonly IEmitterResourceReader _reader;
    readonly Dictionary<string, EmitterSetResource> _sets = [];

    public LoadedEffect(string name, string path)
    {
        Pack = new EffectPack(name, path);
        _vfxb = VfxbReader.Read(Pack.Vfxb());
        _reader = EmitterResourceReaders.For(Pack.Version);
    }

    public EffectPack Pack { get; }

    public EffectAssets? Assets { get; set; }

    public EmitterSetResource Set(string name)
    {
        if (_sets.TryGetValue(name, out EmitterSetResource? known))
            return known;
        if (!Pack.Sets.Contains(name))
            throw new InvalidOperationException($"'{name}' of {Pack.Name} has not been prepared.");
        return _sets[name] = _reader.ReadSet(_vfxb, _vfxb.EmitterSets.First(set => set.Name == name));
    }

    public void Dispose()
    {
        Assets?.Dispose();
        Pack.Dispose();
    }
}
