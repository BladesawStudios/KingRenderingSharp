using System.Numerics;
using BfShaderSharp.Pack;
using BfShaderSharp.Pack.Records;
using KingRenderingSharp.Content.Packs;

namespace KingRenderingSharp.Tests;

public class KingVertexPackerTests
{
    // Two 32-bit floats.
    const uint Pair = 0x80d;

    [Fact]
    public void EverySetOfTextureCoordinatesIsPackedAndALackedOneReadsAsTheFirst()
    {
        float[] stored = [0.1f, 0.2f, 0.5f, 0.6f];
        var data = new byte[stored.Length * sizeof(float)];
        Buffer.BlockCopy(stored, 0, data, 0, data.Length);
        ShapeRecord shape = new(1, 0, [new AttribRecord("_u0", Pair, 0, 0), new AttribRecord("_u2", Pair, 8, 0)], [new StreamRecord(16, BlobKey.Of(data))], [], [], [], []);

        byte[] vertex = KingVertexPacker.Vertices(shape, Matrix4x4.Identity, _ => data);

        var packed = new float[8];
        Buffer.BlockCopy(vertex, 128, packed, 0, packed.Length * sizeof(float));
        Assert.Equal([0.1f, 0.2f, 0.1f, 0.2f, 0.5f, 0.6f, 0.1f, 0.2f], packed);
    }
}
