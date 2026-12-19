using System.Numerics;
using KingRenderingSharp.Content.Rendering.Lighting;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Content.Graphics.Contracts;

/// <summary>What a frame's lighting needs from a game's environment data: the sun, the ambient, and the volume-mask tint.</summary>
internal readonly record struct EnvironmentLighting(
    Vector3 SunColor, Vector3 HemiSky, Vector3 HemiGround, Vector3 VolumeMaskColor, float VolumeMaskIntensity,
    Vector3? EntranceSky = null, Vector3? EntranceGround = null, Vector3? CharacterSunScale = null, float DynamicExposure = 1f);

/// <summary>The grade applied when a finished frame is presented.</summary>
internal readonly record struct PresentGrade(float Saturation, float Brightness, float Gamma)
{
    public static PresentGrade Neutral => new(1f, 1f, 1f);
}

/// <summary>A game's per-frame environment data (palette, sky, clouds, grade).</summary>
internal interface IFrameEnvironment
{
    EnvironmentLighting ResolveLighting(CommonSettings settings);

    PresentGrade PresentGrade { get; }

    // Whether the environment brings geometry of its own (a host's ground), so a frame with no placed actors still draws.
    bool HasOwnGeometry => false;
}
