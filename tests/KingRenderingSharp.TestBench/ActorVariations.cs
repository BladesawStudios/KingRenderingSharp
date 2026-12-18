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

    public static void Apply(RenderActor actor, IRomAccess rom, string actorName, string held, string set = "")
    {
        // TODO: follow $parent, for an actor whose own file leaves its variations to the one it inherits from.
        foreach (string file in Files)
        {
            string path = $"Pack/Actor/{actorName}.pack.zs//{string.Format(file, actorName)}";
            if (!rom.Exists(path) || !rom.ReadByml(path).AsMap.TryGetValue("ModelVariationAnims", out var list))
                continue;
            foreach (var entry in list.AsArray)
                Hold(actor, Path.GetFileNameWithoutExtension(entry.AsMap["Fmab"].String), entry.AsMap.TryGetValue("Frame", out var frame) ? Math.Max(0f, frame.Float) : 0f, set);
        }
        foreach (string entry in held.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] part = entry.Split('=');
            Hold(actor, part[0], part.Length > 1 ? float.Parse(part[1]) : 0f, set);
        }
    }

    // set is "Material.offset=value;...": the held animations' values for those, in place of their curves, such as an eye's texture offset to
    // turn its gaze.
    static void Hold(RenderActor actor, string name, float frame, string set)
    {
        bool found = false;
        if (actor.Model.AvailableTexturePatternAnims.Contains(name))
        {
            actor.TexturePattern.Add(actor.Model.LoadTexturePatternAnim(name)).Seek(frame);
            found = true;
        }
        if (actor.Model.AvailableMaterialAnims.Contains(name))
        {
            var clip = actor.Model.LoadMaterialAnim(name);
            foreach (string entry in set.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] part = entry.Split('=');
                int dot = part[0].LastIndexOf('.');
                string material = part[0][..dot];
                int offset = int.Parse(part[0][(dot + 1)..]);
                foreach (var target in clip.Materials.Where(m => m.Material == material).SelectMany(m => m.Targets).Where(t => t.ByteOffset == offset))
                    target.ConstantBits = BitConverter.SingleToUInt32Bits(float.Parse(part[1]));
            }
            // What it drives, for working out which of a face animation's parameters move the eyes or the mouth.
            if (Environment.GetEnvironmentVariable("KRS_PRINT_MATANIM") == "1")
            {
                foreach (var material in clip.Materials)
                    foreach (var target in material.Targets)
                        Console.WriteLine($"  {material.Material}.{target.Param} [{target.ByteOffset}] = {BitConverter.UInt32BitsToSingle(target.Bits(frame))} at frame {frame}");
                foreach (var shape in actor.Model.Shapes.Where(s => clip.Materials.Any(m => m.Material == s.Material)).DistinctBy(s => s.Material))
                    Console.WriteLine($"  {shape.Material} params: {string.Join(", ", shape.MaterialParams?.Uniforms.Where(u => u.RawSrt is not null).Select(u => $"{u.Name}@{u.Offset}=[{string.Join(" ", u.RawSrt!)}] used {u.Used}") ?? [])}");
            }
            var slot = actor.ShaderParam.Add(clip);
            slot.Playing = false;
            slot.Seek(frame);
            found = true;
        }
        Console.WriteLine(found ? $"holding {name} at frame {frame}"
            : $"no animation {name} in the model; it has material animations: {string.Join(", ", actor.Model.AvailableMaterialAnims)}; texture patterns: {string.Join(", ", actor.Model.AvailableTexturePatternAnims)}");
    }
}
