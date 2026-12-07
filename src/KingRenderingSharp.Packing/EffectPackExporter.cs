using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Effects.Cache;
using PtclSharp.Romfs;
using PtclSharp.Simulation.Resources;

namespace KingRenderingSharp.Packing;

/// <summary>Writes the effect pack of one effect file: what its requested emitter sets draw with.</summary>
static class EffectPackExporter
{
    public static int Run(string romfs, CacheLayout layout, string effect, IReadOnlyList<string> requested, bool force, Action<string> log)
    {
        string path = layout.EffectPack(effect);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using CacheLock gate = CacheLock.Acquire(layout, "effect-" + effect);

        // A pack is rewritten whole, so it keeps the sets it already had.
        IReadOnlyList<string> had = !force && File.Exists(path) ? EffectPackWriter.SetsOf(path) : [];
        if (requested.Count > 0 && requested.All(had.Contains))
            return 0;

        RomfsEffect source = new EffectRomfs(romfs).Open(effect);
        IEmitterResourceReader reader = EmitterResourceReaders.For(source.File.Version);
        var names = source.File.Vfxb.EmitterSets.Select(set => set.Name).ToHashSet();
        if (requested.FirstOrDefault(name => !names.Contains(name)) is { } missing)
        {
            log($"{effect} has no emitter set '{missing}'.");
            return 1;
        }
        string[] sets = requested.Count == 0 ? [.. names] : [.. had.Union(requested)];
        EmitterResource[] emitters = [.. source.File.Vfxb.EmitterSets.Where(set => sets.Contains(set.Name))
            .SelectMany(set => reader.ReadSet(source.File.Vfxb, set).AllEmitters)];

        string unfinished = path + ".tmp";
        using (FileStream output = File.Create(unfinished))
        using (EffectPackWriter writer = new(output, source.File.Version, source.File.Vfxb.Data, sets))
            Write(writer, source, emitters);
        File.Move(unfinished, path, overwrite: true);

        foreach (string message in source.Messages.Distinct())
            log(message);
        log($"{effect}: {sets.Length} sets, {emitters.Length} emitters");
        return 0;
    }

    static void Write(EffectPackWriter writer, RomfsEffect source, EmitterResource[] emitters)
    {
        foreach (int variation in emitters.Select(emitter => emitter.ShaderIndex).Where(index => index >= 0).Distinct())
            if (source.Program(variation) is { } program)
                writer.Program(variation, program);
        foreach (ulong guid in emitters.SelectMany(emitter => emitter.Textures).Where(slot => slot.IsValid).Select(slot => slot.Guid).Distinct())
            if (source.Texture(guid) is { } texture)
                writer.Texture(guid, texture);
        foreach (ulong id in emitters.Select(emitter => emitter.G3dPrimitiveId).Where(id => id != ulong.MaxValue).Distinct())
            if (source.Mesh(id) is { } mesh)
                writer.Mesh(id, mesh);
        foreach (ulong id in emitters.Select(emitter => emitter.VolumePrimitiveId).Where(id => id != ulong.MaxValue).Distinct())
            if (source.Primitive(id) is { } points)
                writer.Primitive(id, points);
    }
}
