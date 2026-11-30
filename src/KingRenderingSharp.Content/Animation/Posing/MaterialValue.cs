namespace KingRenderingSharp.Content.Animation.Posing;

/// <summary>One word of a material parameter: the material and parameter by name, the byte offset inside the parameter, and the word's bits.</summary>
/// <remarks>A texture matrix is addressed as it is authored, mode, scale, rotation and translation, and is baked when the word is written.</remarks>
public readonly record struct MaterialValue(string Material, string Param, int ByteOffset, uint Bits);
