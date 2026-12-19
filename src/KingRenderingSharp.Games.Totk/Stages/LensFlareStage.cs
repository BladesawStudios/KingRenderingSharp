using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Games.Totk.Sky.LensFlare;

namespace KingRenderingSharp.Games.Totk.Stages;

/// <summary>Adds the game's lens flare to the HDR image, before exposure so it lives in the same linear space as the scene.</summary>
internal sealed class LensFlareStage(StageServices services) : IFrameStage, IDisposable
{
    readonly LensFlarePass _lensFlare = new(services.Gl, services.Programs);

    public void Run(FrameContext frame)
    {
        var lighting = frame.Settings;
        if (!lighting.Post.LensFlare)
            return;

        _lensFlare.Run(services.Resources, frame.Targets, frame.Targets.Final, new LensFlarePass.Params(
            Threshold: lighting.Post.LensFlareThreshold,
            GhostSpacing: lighting.Post.LensFlareGhostSpacing,
            HaloTint: Vector3.One,
            HaloRadius: lighting.Post.LensFlareHaloRadius,
            Intensity: Vector3.One * lighting.Post.LensFlareIntensity,
            Exposure: lighting.Camera.Exposure,
            SkyOnly: lighting.Post.LensFlareSkyOnly));
        GLDiagnostics.CheckPass(services.Gl, "lens flare");
    }

    public void Dispose() => _lensFlare.Dispose();
}
