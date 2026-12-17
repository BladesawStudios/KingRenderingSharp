using System.Numerics;
using KingRenderingSharp.Games.Totk.Sky;

namespace KingRenderingSharp.Games.Totk.Tests;

public class SkyLightAnalysisTests
{
    [Fact]
    public void AnEvenGreyCubeGivesLightRelativeToItsOwnBrightness()
    {
        var light = SkyLightAnalysis.Analyze(_ => new Vector3(0.5f), Vector3.UnitZ, Vector3.One);

        float brightness = 0.5f * (0.2989f + 0.5866f + 0.1144f);
        Assert.Equal(brightness / (brightness + 1f), light.Zenith.X, 1e-4f);
        Assert.Equal(0.5f / (brightness + 0.1f), light.Above.Y, 1e-4f);
        Assert.Equal(0.5f * 1.75f / (brightness + 0.1f), light.AmbientSky.Z, 1e-4f);
    }

    [Fact]
    public void TheAmbientTintScalesOnlyTheAmbientPair()
    {
        Vector3 Sample(Vector3 direction) => direction.Y > 0f ? new Vector3(0.1f, 0.2f, 0.4f) : new Vector3(0.3f, 0.2f, 0.1f);

        var plain = SkyLightAnalysis.Analyze(Sample, Vector3.UnitZ, Vector3.One);
        var tinted = SkyLightAnalysis.Analyze(Sample, Vector3.UnitZ, new Vector3(2f, 1f, 0.5f));

        Assert.Equal(plain.AmbientSky.X * 2f, tinted.AmbientSky.X, 1e-4f);
        Assert.Equal(plain.AmbientGround.Z * 0.5f, tinted.AmbientGround.Z, 1e-4f);
        Assert.Equal(plain.Above, tinted.Above);
    }

    [Fact]
    public void TheLookupBehindTheCameraMirrorsDepth()
    {
        List<Vector3> looked = [];
        SkyLightAnalysis.Analyze(direction => { looked.Add(direction); return Vector3.One; }, Vector3.UnitZ, Vector3.One);

        var up = Vector3.Normalize(new Vector3(0f, 1f, 1f));
        Assert.Contains(new Vector3(0f, up.Y, -up.Z), looked);
    }
}
