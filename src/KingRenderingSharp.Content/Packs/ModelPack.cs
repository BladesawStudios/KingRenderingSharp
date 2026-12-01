using System.Collections.Concurrent;
using BfShaderSharp.Pack;
using BfShaderSharp.Pack.Records;
using BfShaderSharp.Prepared;
using KingRenderingSharp.Content.Assets.Sources;

namespace KingRenderingSharp.Content.Packs;

/// <summary>A model's pack and the prepared archives of the shaders it uses, opened together; the sources read from them for as long as the pack lives.</summary>
internal sealed class ModelPack : IDisposable
{
    readonly AssetPack _pack;
    readonly Dictionary<string, PreparedArchive> _archives = new(StringComparer.Ordinal);
    readonly PackTextureFiles _textures;
    readonly ConcurrentDictionary<string, Lazy<PackModelSource>> _sources = new(StringComparer.Ordinal);
    readonly string _modelName;
    readonly string[] _stems = [];

    public ModelPack(string packPath, string shaderDirectory, string modelName)
    {
        _pack = AssetPack.Open(packPath);
        _modelName = modelName;
        try
        {
            if (Directory.Exists(shaderDirectory))
                foreach (string file in Directory.EnumerateFiles(shaderDirectory, "*.bfsp")) _archives[Path.GetFileNameWithoutExtension(file)] = PreparedArchive.Open(file);
            Programs = new PackPrograms(_archives);
            _textures = new PackTextureFiles(_pack);
            _stems = [.. AnimationStems(_pack)];
            Entries = FindModels(_pack, modelName);
            if (Entries.Count == 0) throw new FileNotFoundException($"The pack {packPath} has no model for '{modelName}'");
            Source = SourceOf(Entries[0]);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public PackPrograms Programs { get; }

    /// <summary>The model entries the pack's name asks for, in the pack's order.</summary>
    public IReadOnlyList<string> Entries { get; } = [];

    /// <summary>The first of the <see cref="Entries"/>.</summary>
    public IModelSource Source { get; } = null!;

    public IModelSource SourceOf(string entry) =>
        _sources.GetOrAdd(entry, e => new Lazy<PackModelSource>(() => new PackModelSource(_pack, Programs, _textures, e, _modelName, _stems))).Value;

    /// <summary>A file stem asks for every model of that file; any other name asks for the one <see cref="FindModel"/> gives.</summary>
    public static IReadOnlyList<string> FindModels(AssetPack pack, string name)
    {
        string[] all = name.Contains('.') ? [] : [.. pack.Of(PackEntryKind.Model).Select(e => e.Name).Where(n => n == name || n.StartsWith(name + "/", StringComparison.Ordinal))];
        return all.Length > 0 ? all : FindModel(pack, name) is { } found ? [found] : [];
    }

    // A model of a file that holds several is Stem/Model; the only model of a file goes by its entry.
    public static string NameOf(string entry) => entry[(entry.LastIndexOf('/') + 1)..];

    /// <summary>The model entry a name asks for: a file stem or <c>Stem.Model</c>; the entry is the stem, or <c>Stem/Model</c>.</summary>
    public static string? FindModel(AssetPack pack, string name)
    {
        string stem = name.Contains('.') ? name[..name.IndexOf('.')] : name;
        IEnumerable<string> models = pack.Of(PackEntryKind.Model).Select(e => e.Name);
        return models.FirstOrDefault(n => n == stem || n.StartsWith(stem + "/", StringComparison.Ordinal) && (name == stem || n.EndsWith("/" + name[(stem.Length + 1)..], StringComparison.Ordinal)))
            ?? models.FirstOrDefault();
    }

    // The pack was prepared with only the animations of the stems it was asked for, so the stems are the entries' first segments.
    static IEnumerable<string> AnimationStems(AssetPack pack) =>
        new[] { PackEntryKind.SkeletalAnim, PackEntryKind.MaterialAnim, PackEntryKind.VisibilityAnim }
            .SelectMany(kind => pack.Of(kind)).Select(e => e.Name).Where(n => n.Contains('/')).Select(n => n[..n.IndexOf('/')]).Distinct(StringComparer.Ordinal);

    public void Dispose()
    {
        _textures?.Dispose();
        foreach (PreparedArchive archive in _archives.Values) archive.Dispose();
        _pack.Dispose();
    }
}
