using System.Collections.Concurrent;

namespace KingRenderingSharp.Core.Storage;

/// <summary>A store made of others, to which more can be added while it is in use: the first store gives a name it holds, and otherwise the added ones do.</summary>
/// <remarks>
/// The added stores are searched newest first, and which one gave a name is remembered. They are the programs of the models' packs, where one name is one
/// program whichever pack holds it, and the pack just added is the one about to be asked for; searching them in the order they came cost more with every model loaded.
/// </remarks>
internal sealed class LayeredContentFiles(IContentFiles first) : IContentFiles
{
    readonly List<IContentFiles> _layers = [first];
    readonly HashSet<IContentFiles> _added = [first];
    readonly ConcurrentDictionary<string, IContentFiles> _holders = new(StringComparer.Ordinal);
    readonly object _gate = new();
    IContentFiles[]? _snapshot;

    public void Add(IContentFiles layer)
    {
        lock (_gate)
            if (_added.Add(layer))
            {
                _layers.Add(layer);
                _snapshot = null;
            }
    }

    IContentFiles[] Layers()
    {
        lock (_gate) return _snapshot ??= [.. _layers];
    }

    IContentFiles? Holding(string name)
    {
        if (_holders.TryGetValue(name, out IContentFiles? known)) return known;
        IContentFiles[] layers = Layers();
        IContentFiles? found = layers[0].Exists(name) ? layers[0] : null;
        for (int i = layers.Length - 1; found is null && i > 0; i--)
            if (layers[i].Exists(name)) found = layers[i];
        return found is null ? null : _holders.GetOrAdd(name, found);
    }

    public bool Exists(string name) => Holding(name) is not null;

    public byte[] ReadBytes(string name) => (Holding(name) ?? throw new FileNotFoundException($"No store holds {name}", name)).ReadBytes(name);

    public IEnumerable<string> Enumerate(string pattern) => Layers().SelectMany(l => l.Enumerate(pattern)).Distinct(StringComparer.Ordinal);

    public string Stamp(string name) => Holding(name)?.Stamp(name) ?? "absent";
}
