using BymlSharp;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.TestBench;

/// <summary>Holds the model animations an actor's own files pick for it, such as the high-resolution textures of a cutscene actor, and any named by <c>--hold</c>.</summary>
static class ActorVariations
{
    // An actor's look by its model info, then what it changes for an event, which wins where both name a sampler.
    static readonly string[] Files =
    [
        "Component/ModelInfo/{0}.engine__component__ModelInfo.bgyml",
        "Component/EventColorVariationParam/{0}.game__component__EventColorVariationParam.bgyml",
    ];

    public static void Apply(RenderActor actor, IRomAccess rom, string actorName, string held)
    {
        // TODO: follow $parent, for an actor whose own file leaves its variations to the one it inherits from.
        foreach (string file in Files)
        {
            string path = $"Pack/Actor/{actorName}.pack.zs//{string.Format(file, actorName)}";
            if (!rom.Exists(path) || !rom.ReadByml(path).AsMap.TryGetValue("ModelVariationAnims", out var list))
                continue;
            foreach (var entry in list.AsArray)
                Hold(actor, Path.GetFileNameWithoutExtension(entry.AsMap["Fmab"].String), entry.AsMap.TryGetValue("Frame", out var frame) ? Math.Max(0f, frame.Float) : 0f);
        }
        foreach (string entry in held.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] part = entry.Split('=');
            Hold(actor, part[0], part.Length > 1 ? float.Parse(part[1]) : 0f);
        }
    }

    static void Hold(RenderActor actor, string name, float frame)
    {
        bool found = false;
        if (actor.Model.AvailableTexturePatternAnims.Contains(name))
        {
            actor.TexturePattern.Add(actor.Model.LoadTexturePatternAnim(name)).Seek(frame);
            found = true;
        }
        if (actor.Model.AvailableMaterialAnims.Contains(name))
        {
            var slot = actor.ShaderParam.Add(actor.Model.LoadMaterialAnim(name));
            slot.Playing = false;
            slot.Seek(frame);
            found = true;
        }
        Console.WriteLine(found ? $"holding {name} at frame {frame}" : $"no animation {name} in the model");
    }
}
