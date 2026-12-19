using System.Globalization;
using System.Numerics;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.TestBench;

/// <summary>Parses the bench's actor options and calls what <see cref="RenderActor"/> offers for each.</summary>
static class ActorOptions
{
    // hold is "clip=frame,clip": the animations held at a frame, after the ones the actor's own files hold. set is "Material.offset=value;...": the held
    // material animations' values for those, in place of their curves, such as an eye's texture offset to turn its gaze.
    public static void Hold(RenderActor actor, string hold, string set)
    {
        foreach (string entry in hold.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] part = entry.Split('=');
            float frame = part.Length > 1 ? float.Parse(part[1], CultureInfo.InvariantCulture) : 0f;
            Console.WriteLine(actor.HoldClip(part[0], frame) ? $"holding {part[0]} at frame {frame}"
                : $"no animation {part[0]} in the model; it has material animations: {string.Join(", ", actor.Model.AvailableMaterialAnims)}; texture patterns: {string.Join(", ", actor.Model.AvailableTexturePatternAnims)}");
        }

        foreach (string entry in set.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] part = entry.Split('=');
            int dot = part[0].LastIndexOf('.');
            actor.SetMaterialConstant(part[0][..dot], int.Parse(part[0][(dot + 1)..]), float.Parse(part[1], CultureInfo.InvariantCulture));
        }
    }

    // clip=frame@Prefix+Prefix,...: each layered over the body clip, keeping only the bones whose names start with one of the prefixes, such as the mouth's.
    public static void Face(RenderActor actor, string clips)
    {
        foreach (string entry in clips.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] at = entry.Split('@');
            string[] part = at[0].Split('=');
            var slot = actor.LayerClip(part[0], part.Length > 1 ? float.Parse(part[1], CultureInfo.InvariantCulture) : 0f, at.Length > 1 ? at[1].Split('+') : null);
            Console.WriteLine($"layering {part[0]} over the clip: {slot.Clip.BoneAnims.Count} bones");
        }
    }

    // "<bone>=x,y,z;...": degrees about the model's own axes; "x,y,z,dx,dy,dz" then moves it that far in metres too.
    public static void Bones(RenderActor actor, string text)
    {
        foreach (string entry in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = entry.Split('=');
            float[] v = [.. pair[1].Split(',').Select(p => float.Parse(p, CultureInfo.InvariantCulture))];
            actor.BoneOffsets[pair[0].Trim()] = new(new Vector3(v[0], v[1], v[2]), v.Length >= 6 ? new Vector3(v[3], v[4], v[5]) : default);
        }
    }
}
