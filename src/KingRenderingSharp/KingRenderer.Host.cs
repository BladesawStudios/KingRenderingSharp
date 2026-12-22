namespace KingRenderingSharp;

// The last frame as GL objects, for a host that puts it into a frame of its own. Depth is measured against the camera's planes.
public readonly record struct FrameOutput(uint Texture, uint Framebuffer, uint Depth, int Width, int Height, bool IsTopDown);

// What a host that composites the frame, or lends the renderer what it already has on the card, needs beyond Render.
public sealed partial class KingRenderer
{
    public FrameOutput Output => new(View.OutputTexture, View.OutputFramebuffer, View.DepthTexture, View.Width, View.Height, View.OutputIsTopDown);

    // A texture the host owns, sampled by models under this name (the terrain's material arrays); 0 goes back to the stand-in.
    public void SetExternalTexture(string name, uint texture) => ExternalTextures.Set(name, texture);
}
