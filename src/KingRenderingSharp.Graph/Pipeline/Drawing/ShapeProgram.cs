
namespace KingRenderingSharp.Graph.Pipeline.Drawing;

/// <summary>Which of a shape's programs a pass draws it with.</summary>

internal enum ShapeProgram
{
    GBuffer,
    ZOnly,
    Forward,
    Shadow,

}
