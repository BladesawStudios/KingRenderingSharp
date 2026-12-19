using KingRenderingSharp.Core.Imaging;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Hosting.Models;

namespace KingRenderingSharp.TestBench;

/// <summary>Draws a prepared model the way a host's thumbnail does, through <see cref="ModelView"/>, to a PNG.</summary>
static class ModelViewBench
{
    public static int Run(GpuApi gl, string game, string romfs, CacheLayout cache, string model, int size, string outPath)
    {
        using var view = ModelView.Open(gl, game == "botw" ? KingGame.Botw : KingGame.Totk, romfs, cache, model);
        byte[] rgba = view.ReadRgba8(view.PreviewCamera(), size, size);
        PngWriter.WriteRgba(outPath, size, size, rgba);
        int distinct = new HashSet<uint>(Enumerable.Range(0, rgba.Length / 4).Select(i => BitConverter.ToUInt32(rgba, i * 4))).Count;
        Console.WriteLine($"wrote {outPath}: {distinct} distinct colours");
        return distinct < 64 ? 4 : 0;
    }
}
