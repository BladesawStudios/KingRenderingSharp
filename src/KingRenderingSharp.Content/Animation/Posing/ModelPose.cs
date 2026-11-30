using System.Collections.Immutable;
using System.Numerics;

namespace KingRenderingSharp.Content.Animation.Posing;

/// <summary>A pose a host works out itself and hands to a model: where bones stand, what materials read, which textures their samplers take and which shapes are not drawn.</summary>
/// <remarks>A pose takes the place of every clip the model plays for as long as it is on. What it leaves out stays as the model was prepared.</remarks>
public sealed record ModelPose
{
    /// <summary>Bone name to the bone's matrix in model space; a bone left out stands in the bind pose.</summary>
    public IReadOnlyDictionary<string, Matrix4x4> Bones { get; init; } = ImmutableDictionary<string, Matrix4x4>.Empty;

    /// <summary>The material parameter words that differ from the authored ones; a later word takes a place from an earlier.</summary>
    public IReadOnlyList<MaterialValue> Values { get; init; } = [];

    public IReadOnlyList<TextureSwap> Textures { get; init; } = [];

    /// <summary>The names of the shapes that are not drawn.</summary>
    public IReadOnlySet<string> HiddenShapes { get; init; } = ImmutableHashSet<string>.Empty;
}
