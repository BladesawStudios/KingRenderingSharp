using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Core.Logging;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

namespace KingRenderingSharp.Games.Totk.Sky.Precompute;

/// <summary>Runs the atmosphere precompute again whenever the palette, or the sun's height in whole degrees, changes.</summary>
internal sealed class SkyBake(StageServices services) : IDisposable
{
    readonly SkyPrecomputePass _precompute = new(services.Gl, services.Programs);
    string _key = "\0never";

    public uint BakedInscatter => _precompute.BakedInscatter;

    public void Ensure(SkyPostFx postFx, EnvPalette? palette, string? paletteName, float tint, float sunElevation)
    {
        float tintStep = MathF.Round(Math.Clamp(tint, 0f, 1f) * 20f) / 20f;
        // The bake reads only the sun's height, so the degree it is rounded to is the only part of the sun the table depends on.
        float degrees = MathF.Round(float.RadiansToDegrees(sunElevation));
        // What the palette's own fields (an override of them included) make of the sky is part of the key, not only the palette's name.
        var look = SkyLook.From(palette);
        var tintColor = TintColor(palette, tintStep);
        string key = $"{paletteName}|{tintStep:F2}|{degrees}|{look}|{tintColor}";
        if (key == _key || !_precompute.Available)
            return;

        _key = key;
        Log.Info($"[SkyBake] baking sky LUT for palette '{key}' (rayleigh x{look.RayleighAmplifier:G4}, mie x{look.MieAmplifier:G4})");

        var sun = new Vector3(MathF.Cos(float.DegreesToRadians(degrees)), MathF.Sin(float.DegreesToRadians(degrees)), 0f);
        _precompute.Run(services.Resources, postFx, sun, tintColor, look);
        GLDiagnostics.CheckPass(services.Gl, "sky precompute");
        _precompute.Verify();
    }

    // The fog colour's hue, normalised to its brightest channel.
    // Fog is a better source than the background colour, because a palette with no Rayleigh scattering has a sky that is effectively dense fog.
    static Vector3 TintColor(EnvPalette? palette, float tintStep)
    {
        Vector3 fog = palette?.FogColor ?? Vector3.One;
        float fogMax = MathF.Max(fog.X, MathF.Max(fog.Y, fog.Z));
        Vector3 hue = fogMax > 1e-5f ? fog / fogMax : Vector3.One;
        return Vector3.Lerp(Vector3.One, hue, tintStep);
    }

    public void Dispose() => _precompute.Dispose();
}
