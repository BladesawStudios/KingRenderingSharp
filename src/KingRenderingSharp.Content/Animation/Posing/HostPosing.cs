using System.Numerics;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Assets.Manifests;

namespace KingRenderingSharp.Content.Animation.Posing;

/// <summary>Draws a model as a host's <see cref="ModelPose"/> has it.</summary>
internal static class HostPosing
{
    // Writes the pose's materials, textures and hidden shapes over the model. A texture the model's source cannot give leaves its sampler as authored.
    public static void Apply(LoadedModel model, ModelPose pose)
    {
        MaterialAnimPose.Apply(model, pose.Values);

        List<(string Material, string Sampler, Assets.Textures.LoadedTexture Texture)> swaps = [];
        foreach (TextureSwap swap in pose.Textures)
        {
            if (model.Texture(swap.Texture, swap.Sampler) is { } texture)
                swaps.Add((swap.Material, swap.Sampler, texture));
        }

        TexturePatternPose.Show(model, swaps);
        foreach (LoadedShape shape in model.Shapes) shape.AnimationHidden = pose.HiddenShapes.Contains(shape.Name);
    }

    // The posed bones in the skeleton's order, or null when the model has none to pose.
    public static Matrix4x4[]? World(SkeletonManifest? skeleton, IReadOnlyDictionary<string, Matrix4x4> bones)
    {
        if (skeleton is null || bones.Count == 0)
            return null;

        Matrix4x4[] world = SkeletonPose.BindPoseWorldMatrices(skeleton);
        for (int i = 0; i < world.Length; i++)
        {
            if (bones.TryGetValue(skeleton.Bones[i].Name, out Matrix4x4 posed))
                world[i] = posed;
        }

        return world;
    }
}
