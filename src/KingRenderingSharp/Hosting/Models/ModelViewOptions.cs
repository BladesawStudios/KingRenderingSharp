namespace KingRenderingSharp.Hosting.Models;

/// <summary>How many frames a <see cref="ModelView"/>'s first picture takes and how it is cut out of its background, which differs a little between games.</summary>
/// <param name="FirstPictureFrames">The frames drawn for a first picture, or one that differs from the last by more than the camera and the pose, so the sky bake, shadows and exposure settle.</param>
/// <param name="CutSkyByDepth">Whether the flat sky a game draws is cut out by the scene's depth, in place of the view's own alpha.</param>
/// <param name="FitShadowsToModel">Whether the shadow bias and ambient occlusion radius are set for the size of the parts, as the game's own previews do.</param>
public sealed record ModelViewOptions(int FirstPictureFrames, bool CutSkyByDepth, bool FitShadowsToModel)
{
    /// <summary>What previews of a game's models are drawn with.</summary>
    public static ModelViewOptions For(KingGame game) => game == KingGame.Botw ? new(3, true, true) : new(4, false, false);
}
