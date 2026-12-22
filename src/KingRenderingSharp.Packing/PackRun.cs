using System.Collections.Concurrent;
using System.Reflection;
using BfShaderSharp.Assets;
using KingRenderingSharp.Core.Storage;

namespace KingRenderingSharp.Packing;

/// <summary>Runs the pack preparer for one model or a list of them and reports in the preparer protocol.</summary>
sealed class PackRun(string romfs, CacheLayout cache, IGamePacker packer, bool animations, bool force, IReadOnlyList<string>? layers = null)
{
    const string ResultPrefix = "KRS_RESULT ", VariationPrefix = "KRS_VARIATION ";
    readonly object _output = new();

    void Say(string line)
    {
        lock (_output)
        {
            Console.WriteLine(line);
            Console.Out.Flush();
        }
    }

    /// <summary>Prepares one model, unless a manifest for the name is already in the cache and <c>force</c> is not set; a model file under a name of its own (one made from its content) is thereby prepared once.</summary>
    public int One(string name, IReadOnlyList<string> animationPacks, string? modelFile = null)
    {
        try
        {
            string model = Prepare(name, animationPacks, Say, out string? actor, modelFile: modelFile);
            Say(ResultPrefix + model);
            foreach (var (clip, frame) in actor is null ? [] : packer.Variations(romfs, layers, actor))
                Say($"{VariationPrefix}{clip}\t{frame.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    /// <summary>Prepares every distinct name of the lines; a line starting with + also asks for that model's animations.</summary>
    public int Batch(IEnumerable<string> lines, int jobs)
    {
        List<(string Name, bool Animated, string[] Packs)> names = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string raw in lines.Select(l => l.Trim()).Where(l => l.Length > 0))
        {
            bool animated = raw.StartsWith('+');
            string text = animated ? raw[1..].Trim() : raw;
            // A line is a model name, then optionally | and the comma-separated animation packs the actor names.
            string[] parts = text.Split('|', 2);
            string name = parts[0].Trim();
            if (seen.Add(name)) names.Add((name, animated, parts.Length > 1 ? parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : []));
        }

        Parallel.ForEach(names, new ParallelOptions { MaxDegreeOfParallelism = jobs > 0 ? jobs : Math.Max(1, Environment.ProcessorCount / 2) }, entry =>
        {
            Say("KRS_BEGIN " + entry.Name);
            try
            {
                string model = Prepare(entry.Name, entry.Packs, null, out _, entry.Animated);
                Say($"KRS_DONE {entry.Name}\t{model}");
            }
            catch (Exception exception)
            {
                Say($"KRS_FAIL {entry.Name}\t{exception.GetBaseException().Message.ReplaceLineEndings(" ")}");
            }
        });
        return 0;
    }

    string Prepare(string name, IReadOnlyList<string> animationPacks, Action<string>? log, out string? actorName, bool animatedAnyway = false, string? modelFile = null)
    {
        actorName = null;
        // A name that is an actor's resolves to its model, with the animation archives its pack lists unless the caller named some; a model name resolves to itself.
        using (RomfsFiles files = new(romfs, layers))
        {
            ActorImporter.Resolved? actor = modelFile is null ? ActorImporter.Resolve(files, name) : null;
            if (actor is not null)
            {
                log?.Invoke($"[prepare] resolved actor '{name}' -> model '{actor.ModelName}', anim archives: {(actor.AnimPackNames.Count == 0 ? "(none named)" : string.Join(", ", actor.AnimPackNames))}");
                if (animationPacks.Count == 0) animationPacks = actor.AnimPackNames;
                actorName = name;
                name = actor.ModelName;
            }
        }

        // Actors that share a model are prepared at once by different jobs: one writes it and the rest find it done.
        lock (Writing.GetOrAdd(name, _ => new object()))
            return PrepareModel(name, actorName, animationPacks, log, animatedAnyway, modelFile);
    }

    readonly ConcurrentDictionary<string, object> Writing = new(StringComparer.OrdinalIgnoreCase);

    string PrepareModel(string name, string? actorName, IReadOnlyList<string> animationPacks, Action<string>? log, bool animatedAnyway, string? modelFile)
    {
        if (!force && cache.IsPrepared(name) && !IsFromAnotherTool(cache.ModelPack(name)) && File.Exists(StampFile(name)) == (Stamp.Length > 0) && (Stamp.Length == 0 || File.ReadAllText(StampFile(name)) == Stamp))
        {
            log?.Invoke($"[prepare] {name} is already prepared.");
            return name;
        }

        PreparedPackModel prepared = PackPreparer.Prepare(romfs, name, cache.ModelPack(name), cache.ModelShaders(name), log, animations || animatedAnyway, animationPacks, modelFile, layers);
        WriteStamp(name);
        File.WriteAllText(ToolFile(cache.ModelPack(name)), Tool);
        foreach (string problem in prepared.Problems) log?.Invoke("[prepare] " + problem);
        using (RomfsFiles files = new(romfs, layers))
            foreach ((string file, byte[] data) in ActorImporter.Physics(files, actorName ?? name, name))
            {
                Directory.CreateDirectory(cache.ModelDirectory(name));
                File.WriteAllBytes(Path.Combine(cache.ModelDirectory(name), file), data);
                log?.Invoke($"[prepare] extracted physics asset '{file}'");
            }

        log?.Invoke($"[prepare] {prepared.Name}: {prepared.Shapes} shapes, {prepared.Programs} programs, {prepared.Textures} textures, {prepared.Animations} animations");
        return prepared.Name;
    }


    // What the mod layers were when a model was prepared: their folders and the newest write time of the files that reach a model, so a changed mod is prepared again.
    string? _stamp;

    string Stamp => _stamp ??= MakeStamp();

    string StampFile(string name) => cache.ModelPack(name) + ".layers";

    string MakeStamp()
    {
        if (layers is null || layers.Count == 0) return "";
        long newest = 0;
        foreach (string layer in layers.Where(Directory.Exists))
            foreach (string folder in new[] { "Model", "Tex", "TexToGo", "Pack/Actor" })
            {
                string path = Path.Combine(layer, folder);
                if (!Directory.Exists(path)) continue;
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    newest = Math.Max(newest, File.GetLastWriteTimeUtc(file).Ticks);
            }

        return string.Join('|', layers.Select(Path.GetFullPath)) + "#" + newest;
    }

    void WriteStamp(string name)
    {
        if (Stamp.Length == 0) File.Delete(StampFile(name));
        else File.WriteAllText(StampFile(name), Stamp);
    }

    // A pack made by another build of the tool is made again, so a fix to the preparation reaches models prepared before it. A build is told by its module ids, which
    // are the same for the same code however often it is built. A pack with no record of its build goes by the write times, as packs did before the record.
    static readonly Assembly[] Preparing = [typeof(PackRun).Assembly, .. Directory.EnumerateFiles(AppContext.BaseDirectory, "BfShaderSharp*.dll").Order(StringComparer.Ordinal).Select(Assembly.LoadFrom)];

    static readonly string Tool = string.Join('|', Preparing.Select(a => a.ManifestModule.ModuleVersionId.ToString("N")));

    static string ToolFile(string pack) => pack + ".tool";

    static bool IsFromAnotherTool(string pack)
    {
        if (File.Exists(ToolFile(pack))) return File.ReadAllText(ToolFile(pack)) != Tool;
        return IsOlderThanTool(pack);
    }

    static bool IsOlderThanTool(string pack)
    {
        DateTime built = Preparing
            .Select(a => a.Location).Where(File.Exists).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();
        return File.GetLastWriteTimeUtc(pack) < built;
    }
}
