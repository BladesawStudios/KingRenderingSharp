using KingRenderingSharp.Content.Animation.Clips;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.Tests;

public class ClipLayerTests
{
    static ClipLayer Layer(int frames) => new(new AnimSlot<SkeletalAnimManifest>(new SkeletalAnimManifest { Name = "Default_Surprise", FrameCount = frames, Loop = true }, stepped: false));

    [Fact]
    public void ALayerNamesItsClipAndReportsItsLength()
    {
        var layer = Layer(30);
        Assert.Equal("Default_Surprise", layer.Name);
        Assert.Equal(30f, layer.FrameCount);
    }

    [Fact]
    public void SeekingHoldsTheLayerWithinItsClip()
    {
        var layer = Layer(30);
        layer.Seek(12.5f);
        Assert.Equal(12.5f, layer.Frame);
        layer.Seek(500f);
        Assert.Equal(30f, layer.Frame);
        layer.Seek(-4f);
        Assert.Equal(0f, layer.Frame);
    }

    [Fact]
    public void ALayerPlaysUntilAHostHoldsIt()
    {
        var layer = Layer(30);
        Assert.True(layer.Playing);
        layer.Playing = false;
        Assert.False(layer.Playing);
    }

    [Fact]
    public void AClipOfOneFrameDoesNotPlay() => Assert.False(Layer(1).Playing);
}
