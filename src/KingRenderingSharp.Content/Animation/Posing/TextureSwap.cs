namespace KingRenderingSharp.Content.Animation.Posing;

/// <summary>A texture, named as the model's source names it, for one shader sampler of a material to take.</summary>
public readonly record struct TextureSwap(string Material, string Sampler, string Texture);
