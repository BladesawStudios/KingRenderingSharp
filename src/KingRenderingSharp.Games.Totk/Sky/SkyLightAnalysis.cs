using System.Numerics;
using KingRenderingSharp.Graph.Pipeline;

namespace KingRenderingSharp.Games.Totk.Sky;

/// <summary>
/// The first step of the game's <c>scene_shading_analyzer</c> program, with the engine's built-in parameters and no night darkening:
/// the sky cube's light, divided by its own average brightness.
/// </summary>
internal static class SkyLightAnalysis
{
    const float GreyOffset = 1f;
    const float ColourOffset = 0.1f;
    const float AmbientGain = 1.75f;
    const float AmbientSaturation = 0.75f;
    const float Least = 1e-10f;

    static readonly Vector3 Luma = new(0.2989f, 0.5866f, 0.1144f);

    /// <param name="sample">Reads the cube's fourth mip level at a lookup direction, whose z is mirrored against the world's.</param>
    /// <param name="cameraBack">The camera's backward axis in the world.</param>
    /// <param name="ambientTint">What the shot scales the characters' ambient by.</param>
    public static SceneSkyLight Analyze(Func<Vector3, Vector3> sample, Vector3 cameraBack, Vector3 ambientTint)
    {
        Vector3 average = (sample(Vector3.UnitX) + sample(-Vector3.UnitX) + sample(Vector3.UnitY) + sample(-Vector3.UnitY)
            + sample(Vector3.UnitZ) + sample(-Vector3.UnitZ)) / 6f;
        float brightness = Vector3.Dot(average, Luma);

        Vector3 Grey(Vector3 direction) => new(Vector3.Dot(sample(direction), Luma) / (brightness + GreyOffset));

        var behind = Vector3.Normalize(new Vector3(cameraBack.X, 1f, cameraBack.Z));
        Vector3 Seen(float up) => sample(new Vector3(behind.X, up * behind.Y, -behind.Z));
        Vector3 above = Seen(1f), below = Seen(-1f);

        Vector3 Particle(Vector3 colour) => Resaturate(colour, Saturation(colour)) / (brightness + ColourOffset);
        Vector3 Ambient(Vector3 colour) =>
            Resaturate(colour, AmbientSaturation / MathF.Sqrt(Saturation(colour))) * ambientTint * (AmbientGain / (brightness + ColourOffset));

        return new SceneSkyLight(Grey(Vector3.UnitY), Grey(-Vector3.UnitY), Particle(above), Particle(below), Ambient(above), Ambient(below));
    }

    static float Most(Vector3 colour) => MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z));

    static float Saturation(Vector3 colour) =>
        MathF.Max(1f - MathF.Min(colour.X, MathF.Min(colour.Y, colour.Z)) / (Most(colour) + Least), Least);

    // Scales how far each channel falls below the brightest one.
    static Vector3 Resaturate(Vector3 colour, float scale) => new Vector3(Most(colour)) + (colour - new Vector3(Most(colour))) * scale;

}
