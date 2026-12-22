using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using BfShaderSharp.Assets;
using BfShaderSharp.Bfsha;
using BfShaderSharp.Pack;
using BfShaderSharp.Pack.Records;
using BfShaderSharp.Prepared;
using BfShaderSharp.Preparation;

using KingRenderingSharp.Content.Packs;
using KingRenderingSharp.Core.Storage;

namespace KingRenderingSharp.Packing;

/// <summary>Prepares one model of a game's romfs through BfShaderSharp and writes it into a cache folder in the layout the loader reads.</summary>
/// <remarks>
/// The model's files are read into an asset pack with linear textures and the programs of its three draw passes, the shader archives it uses are prepared with the
/// programs' GLSL written under their reflection names, and the pack is exported. The pack and the prepared archives are temporary.
/// </remarks>
static class PackPreparer
{
    static readonly object ExportGate = new();
    static readonly string[] Passes = ["gsys_assign_gbuffer", "gsys_assign_zonly", "gsys_assign_material", PackModelSource.MovedShadowAssign];


    // A host names a model file for the file it came from and the hash of its bytes (Animal_Bass-3BFC81E3A401); the stem of the file is what the game's Tex files are named for.
    static string OriginalStem(string name)
    {
        int dash = name.LastIndexOf('-');
        return dash > 0 && name.Length - dash - 1 == 12 && name[(dash + 1)..].All(Uri.IsHexDigit) ? name[..dash] : name;
    }

    // Bumped when the prepared archive's content changes, so older shared files are not reused.
    const string SharedFormat = "2";

    // The cache folder, which holds _packs: what is shared between models lives beside it.
    static string CacheRoot(string shaderFolder) => Path.GetDirectoryName(Path.GetDirectoryName(shaderFolder)!)!;

    // The file on disk an archive's path leads to: the archive itself, or for one inside a pack (Breath of the Wild's Bootup_Graphics.pack\Shader\...) the pack file that holds it.
    // The path is taken from the romfs when it is not rooted. Null when no file is found.
    static FileInfo? RealFile(string romfs, string path)
    {
        string current = Path.IsPathRooted(path) ? path : Path.Combine(romfs, path);
        while (!File.Exists(current) && Path.GetDirectoryName(current) is { Length: > 0 } parent) current = parent;
        return File.Exists(current) ? new FileInfo(current) : null;
    }

    // Each archive's tables file: everything of the archive but its stages' text, the same whatever programs are wanted. Built once a process and named by its content.
    static readonly ConditionalWeakTable<BfshaFile, Lazy<(string Name, byte[] Bytes)>> Tables = new();

    static string KeepTables(BfshaFile archive, string sharedFolder)
    {
        (string name, byte[] bytes) = Tables.GetValue(archive, a => new Lazy<(string, byte[])>(() =>
        {
            using MemoryStream output = new();
            ArchivePreparer.Prepare(a, output, 5, 0, null, new Dictionary<string, IReadOnlySet<int>>(), StageText.Reflected);
            byte[] built = output.ToArray();
            return ($"{a.Name}-{Convert.ToHexString(SHA256.HashData(built))[..24]}.tables", built);
        })).Value;
        string file = Path.Combine(sharedFolder, name);
        if (!File.Exists(file))
        {
            Directory.CreateDirectory(sharedFolder);
            try { AtomicFile.Write(file, temporary => File.WriteAllBytes(temporary, bytes)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && File.Exists(file)) { }
        }

        return name;
    }

    // Where the archive prepared for these programs is kept for every model: beside the models' packs, named by the archive file (its name, size and time) and the programs asked of it.
    static string? SharedProgramFile(string romfs, string shaderFolder, string archivePath, string archiveName, string tables, IReadOnlyDictionary<string, IReadOnlySet<int>> wanted)
    {
        try
        {
            FileInfo info = RealFile(romfs, archivePath) ?? throw new FileNotFoundException(archivePath);
            StringBuilder key = new();
            key.Append(SharedFormat).Append('|').Append(Path.GetFileName(archivePath)).Append('|').Append(info.Name).Append('|').Append(info.Length).Append('|').Append(info.LastWriteTimeUtc.Ticks).Append('|').Append(archiveName).Append('|').Append(tables);
            foreach ((string model, IReadOnlySet<int> programs) in wanted.OrderBy(w => w.Key, StringComparer.Ordinal))
                key.Append('|').Append(model).Append(':').Append(string.Join(',', programs.Order()));
            string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToString())))[..24];
            return Path.Combine(CacheRoot(shaderFolder), "_programs", $"{archiveName}-{hash}.bfsp");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    // Linked in under a temporary name and moved into place, so a file another model sees is always whole.
    static void KeepShared(string prepared, string shared)
    {
        try
        {
            AtomicFile.Write(shared, temporary => FileLink.LinkOrCopy(prepared, temporary));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Prepares the model of an actor or model name, which is a file stem or Stem.Model: its pack is written to <paramref name="packPath"/> and the prepared archives of the shaders it uses to <paramref name="shaderFolder"/>.</summary>
    public static PreparedPackModel Prepare(string romfs, string name, string packPath, string shaderFolder, Action<string>? log = null, bool animations = true, IReadOnlyList<string>? animationPacks = null, string? modelFile = null, IReadOnlyList<string>? layers = null)
    {
        string stem = name.Contains('.') ? name[..name.IndexOf('.')] : name;
        Directory.CreateDirectory(Path.GetDirectoryName(packPath)!);
        string temporary = packPath + ".tmp";
        string[] stems = animations ? [stem, stem + "_Animation", .. animationPacks ?? []] : [stem];
        AssetOptions options = new(romfs, stems, TextureSelection.Used, Storage: TextureStorage.Linear, AssignTypes: Passes, Layers: layers, SharedFolder: Path.Combine(Path.GetDirectoryName(Path.GetFullPath(packPath))!, "shared"));
        ProgramUse? use = null;
        AssetResult result;
        // A model file is prepared as it is (an edited model, say) and the pack holds only it; otherwise the model is found in the romfs.
        using (FileStream output = File.Create(temporary))
            result = modelFile is null ? AssetPreparer.Prepare(options, output, u => use = u) : ModelAssetPreparer.Prepare(options, stem, File.ReadAllBytes(modelFile), [], output, u => use = u, OriginalStem(stem));
        if (result.Models == 0)
        {
            File.Delete(temporary);
            throw new FileNotFoundException($"No model matches '{name}' in {romfs}. {string.Join("; ", result.Failures.Take(3).Select(f => f.Reason))}");
        }

        string archives = shaderFolder + ".tmp";
        PrepareArchives(romfs, shaderFolder, archives, use, log);

        // The pack and its archives are moved into place together, so a model is prepared only once both are there.
        if (Directory.Exists(shaderFolder)) Directory.Delete(shaderFolder, true);
        Directory.Move(archives, shaderFolder);
        File.Move(temporary, packPath, true);

        return log is null ? new PreparedPackModel(name, 0, 0, 0, []) : Open(name, packPath, shaderFolder);
    }

    static void PrepareArchives(string romfs, string shaderFolder, string archives, ProgramUse? use, Action<string>? log)
    {
        if (Directory.Exists(archives)) Directory.Delete(archives, true);
        Directory.CreateDirectory(archives);
        if (use is null) return;
        // Only the archives the model's materials name, each already read by the set the programs were chosen from, which the process keeps.
        foreach (string name in use.Archives)
        {
            if (use.Shaders.Find(name) is not var (archive, path)) continue;
            IReadOnlyDictionary<string, IReadOnlySet<int>> wanted = use.Of(name);
            string tables = KeepTables(archive, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(shaderFolder))!, "shared"));
            // When the same programs were prepared before, from this same file, that file is linked from the cache's program folder; it is one file however many models run those programs.
            string target = Path.Combine(archives, name + ".bfsp");
            string? shared = SharedProgramFile(romfs, shaderFolder, path, name, tables, wanted);
            if (shared is not null && File.Exists(shared))
            {
                FileLink.LinkOrCopy(shared, target);
                log?.Invoke($"prepared shaders of {name}");
                continue;
            }

            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            using (FileStream output = File.Create(target))
                ArchivePreparer.PrepareStages(archive, output, tables, wanted, 5, 0, StageText.Reflected, Path.Combine(CacheRoot(shaderFolder), "_stages"));
            if (shared is not null) KeepShared(target, shared);
            log?.Invoke($"prepared shaders of {name} ({clock.ElapsedMilliseconds} ms)");
        }
    }

    // Opens what was written and counts it, which also shows any problem the model has.
    static PreparedPackModel Open(string name, string packPath, string shaderFolder)
    {
        ModelPack opened = new(packPath, shaderFolder, name);
        try
        {
            using AssetPack pack = AssetPack.Open(packPath);
            string packModel = ModelPack.FindModel(pack, name) ?? throw new FileNotFoundException($"The pack has no model for '{name}'");
            ModelRecord record = pack.Model(packModel)!;
            int programs = Directory.EnumerateFiles(shaderFolder, "*.bfsp").Count();
            int textures = pack.Of(PackEntryKind.Texture).Count();
            int anims = pack.Of(PackEntryKind.SkeletalAnim).Count() + pack.Of(PackEntryKind.MaterialAnim).Count() + pack.Of(PackEntryKind.VisibilityAnim).Count();
            List<string> problems = [.. ((PackModelSource)opened.Source).Problems];
            return new PreparedPackModel(name, record.Shapes.Count, programs, textures, problems, anims);
        }
        finally
        {
            opened.Dispose();
        }
    }
}

/// <summary>What preparing a model through a pack wrote: its shape, program and texture counts and the problems met.</summary>
sealed record PreparedPackModel(string Name, int Shapes, int Programs, int Textures, IReadOnlyList<string> Problems, int Animations = 0);
