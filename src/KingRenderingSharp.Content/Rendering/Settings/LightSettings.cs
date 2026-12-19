using System.Numerics;
using KingRenderingSharp.Content.Rendering.Lighting;

namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>The sun, the backdrop and how much of each light reaches the picture.</summary>
public sealed class LightSettings : SettingsGroup
{
    BackgroundMode _background = BackgroundMode.Color;
    Vector3 _backgroundColor = new(0.000075f, 0.00008f, 0.0001f);
    float _sunElevation = 0.6f, _sunAzimuth, _ambientScale = 1f, _midScale = 1f, _highlightScale = 1f, _emissionScale = 1f, _defaultBakeStrength = 1f;
    bool _characterLocalLightMask = true;

    [Setting("Background", SettingOrigin.User, "What is behind the models: the game's sky, a flat colour, or nothing for a picture with transparency.")]
    public BackgroundMode Background { get => _background; set => Set(ref _background, value); }

    [Setting("Background colour", SettingOrigin.User, "The flat backdrop's linear HDR colour, standing in for scenery that is not drawn.")]
    public Vector3 BackgroundColor { get => _backgroundColor; set => Set(ref _backgroundColor, value); }

    [Setting("Sun elevation", SettingOrigin.User, "The sun's height above the horizon in radians, where the game takes it from the time of day.", Min = -1.6, Max = 1.6)]
    public float SunElevation { get => _sunElevation; set => Set(ref _sunElevation, value); }

    [Setting("Sun azimuth", SettingOrigin.User, "The sun's compass direction in radians, where the game takes it from the time of day.", Min = -3.2, Max = 3.2)]
    public float SunAzimuth { get => _sunAzimuth; set => Set(ref _sunAzimuth, value); }

    [Setting("Ambient scale", SettingOrigin.User, "Multiplies the sky and ground light; 1 is the game's.", Min = 0, Max = 4)]
    public float AmbientScale { get => _ambientScale; set => Set(ref _ambientScale, value); }

    [Setting("Mid scale", SettingOrigin.User, "Multiplies the middle of the toon ramp; 1 is the game's.", Min = 0, Max = 4)]
    public float MidScale { get => _midScale; set => Set(ref _midScale, value); }

    [Setting("Highlight scale", SettingOrigin.User, "Multiplies the lit end of the toon ramp; 1 is the game's.", Min = 0, Max = 4)]
    public float HighlightScale { get => _highlightScale; set => Set(ref _highlightScale, value); }

    [Setting("Emission scale", SettingOrigin.User, "Multiplies what materials glow with; 1 is the game's.", Min = 0, Max = 8)]
    public float EmissionScale { get => _emissionScale; set => Set(ref _emissionScale, value); }

    [Setting("Default bake strength", SettingOrigin.Game, "The share of baked lighting a static object with none of its own gets, 0 to 1; the game's is 1 (the object-bake default of its scene material).", Min = 0, Max = 1)]
    public float DefaultBakeStrength { get => _defaultBakeStrength; set => Set(ref _defaultBakeStrength, value); }

    [Setting("Character local-light mask", SettingOrigin.Game, "On, a character keeps its toon edge term only where a local light falls, as the game does; off, it keeps it everywhere, as a lit cutscene face does.")]
    public bool CharacterLocalLightMask { get => _characterLocalLightMask; set => Set(ref _characterLocalLightMask, value); }
}
