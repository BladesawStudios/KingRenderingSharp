namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>What the lens and the film do to the picture.</summary>
public sealed class CameraSettings : SettingsGroup
{
    float _exposure = 1f, _edgeFovDegrees;
    AntiAliasingMode _antiAliasing = AntiAliasingMode.Supersample2x;

    [Setting("Exposure", SettingOrigin.User, "Scales the HDR frame into the tonemap. TotK has no auto exposure, so its own is 1.", Min = 0, Max = 16)]
    public float Exposure { get => _exposure; set => Set(ref _exposure, value); }

    [Setting("Edge field of view", SettingOrigin.User, "The widest lens in degrees the characters' toon edge is worked out for; zero leaves it the camera's own, as in the game.", Min = 0, Max = 120)]
    public float EdgeFovDegrees { get => _edgeFovDegrees; set => Set(ref _edgeFovDegrees, value); }

    [Setting("Anti-aliasing", SettingOrigin.Performance, "How edges are smoothed: off, FXAA, or drawing at twice the size on each side and averaging down; the game uses neither.")]
    public AntiAliasingMode AntiAliasing { get => _antiAliasing; set => Set(ref _antiAliasing, value); }
}
