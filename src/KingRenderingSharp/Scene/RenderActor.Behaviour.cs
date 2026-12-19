using System.Numerics;
using KingRenderingSharp.Content.Animation.Clips;

namespace KingRenderingSharp.Scene;

/// <summary>A turn and a move put on a bone after the clips: degrees about the model's own axes, turning the bone and all it carries about the bone's position, then metres along them.</summary>
public readonly record struct BoneOffset(Vector3 Degrees, Vector3 Move = default);

public partial class RenderActor
{
    /// <summary>Turns and moves applied to named bones after the clips, every frame, and carried down to their children; a face's corner bones are moved so to change an expression.</summary>
    public Dictionary<string, BoneOffset> BoneOffsets { get; } = new(StringComparer.Ordinal);

    /// <summary>Plays the model's clip of this name, matched without regard to case, from <paramref name="startSeconds"/> in.</summary>
    /// <exception cref="ArgumentException">The model has no such clip; the message lists the ones it has.</exception>
    public void PlayClip(string name, float startSeconds = 0f)
    {
        var names = Model.AvailableAnims;
        PlaySkeletal(Model.LoadSkeletalAnim(names.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"no clip {name}; the model has: {string.Join(", ", names)}")));
        if (startSeconds > 0f)
            AdvanceAnimation(startSeconds);
    }

    /// <summary>Holds a clip over the body clip at a frame, replacing only the bones it animates, or only those whose names start with one of <paramref name="bonePrefixes"/>.</summary>
    public AnimSlot<SkeletalAnimManifest> LayerClip(string name, float frame, IReadOnlyList<string>? bonePrefixes = null)
    {
        var clip = Model.LoadSkeletalAnim(name);
        if (bonePrefixes is { Count: > 0 })
        {
            clip = new SkeletalAnimManifest
            {
                // Named for its bones too: a layer is a slot by name, and the eyes and the mouth of one clip may be held at different frames.
                Name = $"{clip.Name}@{string.Join('+', bonePrefixes)}", FrameCount = clip.FrameCount, Loop = clip.Loop, RotationIsQuaternion = clip.RotationIsQuaternion,
                ScalingMode = clip.ScalingMode, BoneAnims = clip.BoneAnims.Where(b => bonePrefixes.Any(p => b.BoneName.StartsWith(p, StringComparison.Ordinal))).ToList(),
            };
        }

        var slot = SkeletalLayers.Add(clip);
        slot.Playing = false;
        slot.Seek(frame);
        return slot;
    }

    /// <summary>Holds the model's texture pattern or material animation of this name at a frame.</summary>
    /// <returns>False when the model has neither.</returns>
    public bool HoldClip(string name, float frame)
    {
        bool found = false;
        if (Model.AvailableTexturePatternAnims.Contains(name))
        {
            TexturePattern.Add(Model.LoadTexturePatternAnim(name)).Seek(frame);
            found = true;
        }
        if (Model.AvailableMaterialAnims.Contains(name))
        {
            var slot = ShaderParam.Add(Model.LoadMaterialAnim(name));
            slot.Playing = false;
            slot.Seek(frame);
            found = true;
        }

        return found;
    }

    /// <summary>Replaces what the held material animations drive at a byte offset of a material with a constant, such as an eye's texture offset that turns its gaze.</summary>
    public void SetMaterialConstant(string material, int byteOffset, float value)
    {
        foreach (var slot in ShaderParam.Slots)
            foreach (var target in slot.Clip.Materials.Where(m => m.Material == material).SelectMany(m => m.Targets).Where(t => t.ByteOffset == byteOffset))
                target.ConstantBits = BitConverter.SingleToUInt32Bits(value);
    }

    // The clips' pose with each offset bone moved from its place in them; a child starts from its parent's move.
    Matrix4x4[] WithBoneOffsets(Matrix4x4[] world)
    {
        var bones = Model.Skeleton!.Bones;
        foreach (string name in BoneOffsets.Keys.Where(name => bones.All(b => b.Name != name)))
            throw new ArgumentException($"no bone {name}; the model has: {string.Join(", ", bones.Select(b => b.Name))}");

        var moved = new Matrix4x4[world.Length];
        var posed = new Matrix4x4[world.Length];
        for (int i = 0; i < world.Length; i++)
        {
            int parent = bones[i].ParentIndex;
            moved[i] = parent >= 0 && parent < i ? moved[parent] : Matrix4x4.Identity;
            if (BoneOffsets.TryGetValue(bones[i].Name, out var offset))
            {
                var turn = Matrix4x4.CreateRotationX(float.DegreesToRadians(offset.Degrees.X))
                    * Matrix4x4.CreateRotationY(float.DegreesToRadians(offset.Degrees.Y))
                    * Matrix4x4.CreateRotationZ(float.DegreesToRadians(offset.Degrees.Z));
                if (offset.Move != default)
                    turn *= Matrix4x4.CreateTranslation(offset.Move);
                var pivot = Vector3.Transform(world[i].Translation, moved[i]);
                moved[i] *= Matrix4x4.CreateTranslation(-pivot) * turn * Matrix4x4.CreateTranslation(pivot);
            }

            posed[i] = world[i] * moved[i];
        }

        return posed;
    }
}
