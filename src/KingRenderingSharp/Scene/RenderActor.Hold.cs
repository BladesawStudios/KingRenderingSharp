using KingRenderingSharp.Content.Animation.Clips;

namespace KingRenderingSharp.Scene;

public partial class RenderActor
{
    // Makes the actor's material and texture pattern animations exactly these clips, each held at its frame, for a host that keeps its own timeline.
    // Skeletal and visibility animation are left as they are.
    public void HoldAnimations(IReadOnlyList<(MaterialAnimManifest Clip, float Frame)> materials, IReadOnlyList<(TexturePatternAnimManifest Clip, float Frame)> patterns)
    {
        Sync(ShaderParam, materials);
        Sync(TexturePattern, patterns);
    }

    static void Sync<T>(AnimChannel<T> channel, IReadOnlyList<(T Clip, float Frame)> wanted) where T : class, IAnimClip
    {
        foreach (var slot in channel.Slots.ToList())
            if (!wanted.Any(w => ReferenceEquals(w.Clip, slot.Clip)))
                channel.Remove(slot.Name);

        foreach (var (clip, frame) in wanted)
        {
            var slot = channel.Slots.FirstOrDefault(s => ReferenceEquals(s.Clip, clip));
            if (slot is null)
            {
                slot = channel.Add(clip);
                slot.Playing = false;
            }

            slot.Seek(frame);
        }
    }
}
