using KingRenderingSharp.Content.Animation.Clips;

namespace KingRenderingSharp.Scene;

/// <summary>A clip held over an actor's body clip, which a host moves to another frame or lets play.</summary>
public sealed class ClipLayer
{
    readonly AnimSlot<SkeletalAnimManifest> _slot;

    internal ClipLayer(AnimSlot<SkeletalAnimManifest> slot) => _slot = slot;

    public string Name => _slot.Name;

    public float FrameCount => _slot.Clip.FrameCount;

    public float Frame => _slot.Frame;

    public bool Playing { get => _slot.Playing; set => _slot.Playing = value; }

    public void Seek(float frame) => _slot.Seek(frame);
}
