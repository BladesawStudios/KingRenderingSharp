using KingRenderingSharp.Gpu;
using KingRenderingSharp.Content.Graphics.Ubos;
using KingRenderingSharp.Graph.Pipeline.Passes;

namespace KingRenderingSharp.Graph.Pipeline.Frame;

/// <summary>Draws blended materials and effects over the resolved scene.</summary>
internal sealed class ForwardStage(StageServices services, ForwardPass forward) : IFrameStage
{
    public void Run(FrameContext frame)
    {
        FrameSetup setup = frame.Setup;
        var view = new SceneEffectView(setup.Cam, frame.Targets.LinearDepth.Handle, frame.Targets.Width, frame.Targets.Height,
            setup.SunWorld, setup.SunColor, setup.HemiSky, forward.EnvironmentCube, forward.SkyLight);
        forward.Run(services.Resources, frame.Targets, setup.Groups, services.Drawer, frame.Settings.Camera.Exposure / MathF.Max(1e-4f, frame.Settings.Light.EmissionScale),
            frame.Request.Effects, view);
        GLDiagnostics.CheckPass(services.Gl, "forward pass");
        services.Resources.BindCamera(FrameUniformKeys.SceneCamera);
    }
}
