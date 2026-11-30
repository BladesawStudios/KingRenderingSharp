using KingRenderingSharp.Content.Animation.Clips;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Assets.Textures;

namespace KingRenderingSharp.Content.Animation.Posing;

/// <summary>
/// Applies a <see cref="TexturePatternAnimManifest"/> to a loaded model for one frame, by writing each affected shape's <see
/// cref="LoadedShape.SamplerOverrides"/>.
/// </summary>
internal static class TexturePatternPose
{
    // One anim and the frame to sample it at.
    public readonly record struct Playing(TexturePatternAnimManifest Anim, float Frame);

    public static void Apply(LoadedModel model, IReadOnlyList<Playing> playing, TextureCache textures)
    {
        var swaps = new List<(string Material, string Sampler, LoadedTexture Texture)>();

        foreach (var (anim, frame) in playing)
        {
            foreach (var mat in anim.Materials)
            {
                foreach (var sampler in mat.Samplers)
                {
                    int index = sampler.Evaluate(frame);
                    var binding = anim.BindingFor(index, sampler.Sampler);
                    if (binding is null)
                        continue;
                    if (textures.Load(binding) is { } texture)
                        swaps.Add((mat.Material, sampler.Sampler, texture));
                }
            }
        }

        Show(model, swaps);
    }

    // Puts these textures on the samplers of their materials, a later one taking a sampler from an earlier, and takes every other swap off.
    public static void Show(LoadedModel model, IEnumerable<(string Material, string Sampler, LoadedTexture Texture)> swaps)
    {
        var byMaterial = new Dictionary<string, Dictionary<string, LoadedTexture>>(StringComparer.Ordinal);
        foreach (var (material, sampler, texture) in swaps)
        {
            if (!byMaterial.TryGetValue(material, out var overrides))
                byMaterial[material] = overrides = new Dictionary<string, LoadedTexture>(StringComparer.Ordinal);
            overrides[sampler] = texture;
        }

        // One material can back several shapes, and the swap applies to all of them - a swap names a MATERIAL, not a shape.
        foreach (var shape in model.Shapes)
            shape.SamplerOverrides = byMaterial.GetValueOrDefault(shape.Material);
    }

    public static void Clear(LoadedModel model)
    {
        foreach (var shape in model.Shapes)
            shape.SamplerOverrides = null;
    }
}
