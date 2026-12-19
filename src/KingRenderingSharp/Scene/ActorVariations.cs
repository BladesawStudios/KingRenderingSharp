using BymlSharp;
using KingRenderingSharp.Core.Rom;

namespace KingRenderingSharp.Scene;

/// <summary>Finds the model animations an actor's own files pick for it, from its model info and the colour variation it changes for an event.</summary>
public static class ActorVariations
{
    // An actor's look by its model info, then what it changes for an event, which wins where both name a sampler.
    static readonly string[] Files =
    [
        "Component/ModelInfo/{0}.engine__component__ModelInfo.bgyml",
        "Component/EventColorVariationParam/{0}.game__component__EventColorVariationParam.bgyml",
    ];

    /// <summary>The actor with the clips its files hold. Reads the romfs; safe on any thread.</summary>
    public static PreparedActor Prepare(IRomAccess rom, string actorName, string modelName) => new(actorName, modelName, ClipsOf(rom, actorName));

    static List<HeldClip> ClipsOf(IRomAccess rom, string actorName)
    {
        var clips = new List<HeldClip>();
        // TODO: follow $parent, for an actor whose own file leaves its variations to the one it inherits from.
        foreach (string file in Files)
        {
            string path = $"Pack/Actor/{actorName}.pack.zs//{string.Format(file, actorName)}";
            if (!rom.Exists(path) || !rom.ReadByml(path).AsMap.TryGetValue("ModelVariationAnims", out var list))
                continue;
            foreach (var entry in list.AsArray)
                clips.Add(new(Path.GetFileNameWithoutExtension(entry.AsMap["Fmab"].String), entry.AsMap.TryGetValue("Frame", out var frame) ? Math.Max(0f, frame.Float) : 0f));
        }

        return clips;
    }
}
