using BymlSharp;

namespace KingRenderingSharp.Core.Rom;

/// <summary>Reads the model animations an actor's own files pick for it, from its model info and the colour variation it changes for an event.</summary>
internal static class ActorVariationFiles
{
    // An actor's look by its model info, then what it changes for an event, which wins where both name a sampler.
    static readonly string[] Files =
    [
        "Component/ModelInfo/{0}.engine__component__ModelInfo.bgyml",
        "Component/EventColorVariationParam/{0}.game__component__EventColorVariationParam.bgyml",
    ];

    // A file that leaves its variations to the one it inherits from names it as $parent, a chain that is a few files long at most.
    const int MaxParents = 8;

    /// <summary>The clip names and frames the actor's files hold, in the order they are held. Reads the romfs; safe on any thread.</summary>
    public static List<(string Clip, float Frame)> ClipsOf(IRomAccess rom, string actorName)
    {
        var clips = new List<(string, float)>();
        foreach (string file in Files)
        {
            if (VariationsOf(rom, $"Pack/Actor/{actorName}.pack.zs//{string.Format(file, actorName)}") is not { } list)
                continue;
            foreach (var entry in list.AsArray)
                clips.Add((Path.GetFileNameWithoutExtension(entry.AsMap["Fmab"].String), entry.AsMap.TryGetValue("Frame", out var frame) ? Math.Max(0f, frame.Float) : 0f));
        }

        return clips;
    }

    // The file's own variations, or those of the file it inherits from where it has none.
    static Byml? VariationsOf(IRomAccess rom, string path)
    {
        for (int depth = 0; depth <= MaxParents; depth++)
        {
            if (!rom.Exists(path))
                return null;
            var map = rom.ReadByml(path).AsMap;
            if (map.TryGetValue("ModelVariationAnims", out var list))
                return list;
            if (!map.TryGetValue("$parent", out var parent))
                return null;
            path = ParentPath(parent.String);
        }

        return null;
    }

    // "Work/Component/ModelInfo/Armor_001_Head.engine__component__ModelInfo.gyml" is that file, packed with the actor it is named for.
    static string ParentPath(string parent)
    {
        string inner = parent.StartsWith("Work/", StringComparison.Ordinal) ? parent["Work/".Length..] : parent;
        string file = Path.GetFileName(inner);
        return $"Pack/Actor/{file[..file.IndexOf('.')]}.pack.zs//{inner[..^".gyml".Length]}.bgyml";
    }
}
