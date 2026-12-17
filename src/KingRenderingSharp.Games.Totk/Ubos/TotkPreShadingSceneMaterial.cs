using System.Numerics;
using KingRenderingSharp.Content.Graphics.Ubos;
using static KingRenderingSharp.Games.Totk.Ubos.TotkSceneMaterialLayout;

namespace KingRenderingSharp.Games.Totk.Ubos;

/// <summary>
/// The first slots of the scene-shading array that <c>preshading_field</c> reads to light the surface from the sky and the ground: how much of the
/// ambient comes from the cube map, whose share is zero within 80 m of the camera otherwise, and the two colours it fades to beyond that, which are the
/// ones the rest of the frame is lit with.
/// </summary>
static class TotkPreShadingSceneMaterial
{
    // Entries of the array, in vec4 slots from its start.
    const int CubeAmbientSlot = 1, SkySlot = 2, GroundSlot = 3, SlotBytes = 16;

    // The character pass's copy: its filter is wider, and its toon edge steps at most one half-resolution texel, which the whole resolution
    // ratio takes two or three into the shape as a dark line inside the rim.
    public static Ubo ForCharacters(ReadOnlyMemory<byte> field, string key, float shadowFilterTexels)
    {
        var block = new UboWriter(Spec, field.Span);
        block.SetAt(ConstDepthShadowCharaPcf, CharacterFilterScale * shadowFilterTexels);
        block.SetAt(DynamicResolutionRatio, 1f);
        return block.ToUbo(key);
    }

    // The game's filter width shows flecks without its temporal anti-aliasing, so characters are read through twice it.
    const float CharacterFilterScale = 2f;

    // The scene's block with these slots set, kept apart so nothing else that reads the block sees them.
    public static Ubo From(ReadOnlyMemory<byte> sceneMaterial, string key, Vector3 sky, Vector3 ground, float shadowFilterTexels)
    {
        var block = new UboWriter(Spec, sceneMaterial.Span);

        // The width of the filter the character shadows are read through, in cascade texels: the game steps four taps this far from the point, each of them already smoothed.
        block.SetAt(ConstDepthShadowCharaPcf, shadowFilterTexels);
        block.SetAt(SceneShadingInfoExposureBase + CubeAmbientSlot * SlotBytes, 1f, 1f, 1f, 0f);
        block.SetAt(SceneShadingInfoExposureBase + SkySlot * SlotBytes, sky.X, sky.Y, sky.Z, 0f);
        block.SetAt(SceneShadingInfoExposureBase + GroundSlot * SlotBytes, ground.X, ground.Y, ground.Z, 0f);
        return block.ToUbo(key);
    }
}
