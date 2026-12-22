using System.Text.Json;
using System.Text.Json.Serialization;
using KingRenderingSharp.Content.Assets.Manifests;
using KingRenderingSharp.Core.Storage;

namespace KingRenderingSharp.Content.Animation.Clips;

/// <summary>
/// A complete texture pattern animation, which can swap textures on several
/// materials via the animation system.
/// Loaded from <c>&lt;Model&gt;.&lt;AnimName&gt;.texpat.json</c> in the cache
/// </summary>
public sealed class TexturePatternAnimManifest : IAnimClip
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("frame_count")] public int FrameCount { get; set; }
    [JsonPropertyName("loop")] public bool Loop { get; set; }
    
    // All the textures the animation may select.
    [JsonPropertyName("textures")] public List<TexturePatternTextureEntry> Textures { get; set; } = [];
    [JsonPropertyName("materials")] public List<TexturePatternMaterialEntry> Materials { get; set; } = [];




    internal SamplerBinding? BindingFor(int textureIndex, string samplerKey) =>
        textureIndex < 0 || textureIndex >= Textures.Count ? null : Textures[textureIndex].BindingFor(samplerKey);
}
