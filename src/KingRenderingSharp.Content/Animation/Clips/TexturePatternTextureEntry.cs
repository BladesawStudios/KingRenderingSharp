using System.Text.Json.Serialization;
using KingRenderingSharp.Content.Assets.Manifests;

namespace KingRenderingSharp.Content.Animation.Clips;

/// <summary>
/// Metadata for a texture selectable by a texture pattern animation.
/// </summary>
internal sealed class TexturePatternTextureEntry
{
    [JsonPropertyName("texture")] public string Texture { get; set; } = "";
    // File name relative to the data directory, or empty if the texture failed to export
    [JsonPropertyName("file")] public string File { get; set; } = "";
    // TODO: Make this an enum when we clean up the texture loading system.
    [JsonPropertyName("format")] public string Format { get; set; } = "";
    [JsonPropertyName("width")] public int Width { get; set; }
    [JsonPropertyName("height")] public int Height { get; set; }
    // The container's channel-selector bytes, as a sampler binding's; null on a pattern exported before they were written.
    [JsonPropertyName("comp_select")] public int[]? CompSelect { get; set; }

    // The texture as a shader sampler binds it, or null for one that has no file.
    public SamplerBinding? BindingFor(string samplerKey) => string.IsNullOrEmpty(File) ? null : new SamplerBinding
    {
        Unit = -1, // the unit belongs to the shape's own sampler list
        Key = samplerKey,
        Assigned = samplerKey,
        Texture = Texture,
        File = File,
        Format = Format,
        Width = Width,
        Height = Height,
        CompSelect = CompSelect,
    };
}
