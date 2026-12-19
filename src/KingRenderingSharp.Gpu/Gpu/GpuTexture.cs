

namespace KingRenderingSharp.Gpu;

/// <summary>A GL texture handle with its size.</summary>
internal readonly record struct GpuTexture(uint Handle, int Width, int Height);
