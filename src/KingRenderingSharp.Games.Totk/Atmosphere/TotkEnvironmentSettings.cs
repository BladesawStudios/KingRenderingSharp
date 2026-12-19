using System.Numerics;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Games.Totk.Atmosphere.Clouds;
using KingRenderingSharp.Games.Totk.Atmosphere.Palettes;

namespace KingRenderingSharp.Games.Totk.Atmosphere;

/// <summary>The palette, sky, cloud, haze and gloom settings of Tears of the Kingdom, which the other game has no counterpart of.</summary>
public sealed class TotkEnvironmentSettings : SettingsGroup
{
    string _palette = EnvPaletteLibrary.StudioLightPaletteName;
    string? _shot;
    float _atmosphere = 1f, _volumeFogMask = 1f, _entranceAuthored = 1f, _entranceScale = 1f, _skyFogStrength = 1f, _skyPaletteTint, _skyHorizonHaze;
    float _sunRadius = 2f, _moonRadius = 1.5f, _sunSprite = 1f, _moonSprite = 1f, _moonElevation = 0.6f, _moonAzimuth = 3.1416f;
    float _cloudBrightness = 1f;
    float? _cloudSeconds;
    bool _realCloudDome = true, _realSkyShader = true, _skyFog = true, _fog = true, _volumeMaskEffect = true, _fieldHaze = true, _gloom = true;
    bool _showSun = true, _showMoon = true, _animateClouds = true;
    int _moonPhase = 4, _cloudWeather;
    CloudFadeSettings _cloudFade = new();
    Vector2 _cloudWind = CloudLayerResolver.CapturedWind;
    readonly bool[] _cloudLayers = [true, true, true];

    public TotkEnvironmentSettings() => PaletteOverrides = new(Touch);

    [Setting("Palette", SettingOrigin.Game, "The game's environment palette (an EnvPalette name from its romfs) the frame is lit and coloured by.")]
    public string PaletteName { get => _palette; set => Set(ref _palette, value); }

    [Setting("Shot", SettingOrigin.Game, "One of the game's cutscene shots (a DemoShot name from its romfs) laid over the palette; empty for none.")]
    public string? ShotName { get => _shot; set => Set(ref _shot, value); }

    /// <summary>Palette fields the user replaces; changing them counts as a change of this group.</summary>
    public PaletteOverrides PaletteOverrides { get; }

    [Setting("Atmosphere intensity", SettingOrigin.User, "Scales the sky's scattering; 1 is the game's.", Min = 0, Max = 4)]
    public float AtmosphereIntensity { get => _atmosphere; set => Set(ref _atmosphere, value); }

    [Setting("Real cloud dome", SettingOrigin.Game, "Draws the game's cloud dome programs; off leaves the sky without clouds.")]
    public bool UseRealCloudDome { get => _realCloudDome; set => Set(ref _realCloudDome, value); }

    [Setting("Real sky shader", SettingOrigin.Game, "Draws the sky with the game's sky program; off uses the palette's flat colours.")]
    public bool UseRealSkyShader { get => _realSkyShader; set => Set(ref _realSkyShader, value); }

    [Setting("Sky fog", SettingOrigin.Game, "Applies the game's palette fog to the sky itself.")]
    public bool UseSkyFog { get => _skyFog; set => Set(ref _skyFog, value); }

    [Setting("Fog", SettingOrigin.Game, "The scatter and fog the game's pre-shading passes apply to the lit scene.")]
    public bool UseFog { get => _fog; set => Set(ref _fog, value); }

    [Setting("Volume fog mask", SettingOrigin.User, "How much of the screen the fog volume mask covers; the game's pre-shading applies the palette's low fog and volume tint only there, and what its mask holds out of doors is not known.", Min = 0, Max = 1)]
    public float VolumeFogMask { get => _volumeFogMask; set => Set(ref _volumeFogMask, value); }

    [Setting("Volume mask effect", SettingOrigin.Game, "Uses the game's own cylinder of fog around the camera as the volume mask, in place of the share above. Needs the effect prepared.")]
    public bool UseVolumeMaskEffect { get => _volumeMaskEffect; set => Set(ref _volumeMaskEffect, value); }

    [Setting("Field haze", SettingOrigin.Game, "Plays the game's field haze, the pale warm veil over the distance, around the camera wherever a sky is drawn.")]
    public bool UseFieldHaze { get => _fieldHaze; set => Set(ref _fieldHaze, value); }

    [Setting("Entrance ambient authored", SettingOrigin.Game, "Lights the hall seen through a shrine's doorway with the game's DungeonEntranceParam colours (1) or the frame's own ambient (0).", Min = 0, Max = 1)]
    public float EntranceAmbientAuthored { get => _entranceAuthored; set => Set(ref _entranceAuthored, value); }

    [Setting("Entrance ambient scale", SettingOrigin.User, "How much of the hall's light there is; the game's is all of its colours, once.", Min = 0, Max = 4)]
    public float EntranceAmbientScale { get => _entranceScale; set => Set(ref _entranceScale, value); }

    [Setting("Sky fog strength", SettingOrigin.User, "Scales the fog the pre-shading applies; 1 is the game's.", Min = 0, Max = 4)]
    public float SkyFogStrength { get => _skyFogStrength; set => Set(ref _skyFogStrength, value); }

    [Setting("Sky palette tint", SettingOrigin.User, "How far the sky table is tinted toward the hue of the palette's fog colour; 0 leaves the game's.", Min = 0, Max = 1)]
    public float SkyPaletteTint { get => _skyPaletteTint; set => Set(ref _skyPaletteTint, value); }

    [Setting("Sky horizon haze", SettingOrigin.User, "How far the sky shader blends the palette's fog colour into the table where it is thick, toward the horizon; 0 is the game's.", Min = 0, Max = 1)]
    public float SkyHorizonHaze { get => _skyHorizonHaze; set => Set(ref _skyHorizonHaze, value); }

    [Setting("Gloom", SettingOrigin.Game, "Composes the host's gloom into the G-buffer with the game's own programs, where the host supplies one.")]
    public bool UseGloom { get => _gloom; set => Set(ref _gloom, value); }

    [Setting("Show sun", SettingOrigin.Game, "Draws the game's sun sprite in the sky.")]
    public bool ShowSun { get => _showSun; set => Set(ref _showSun, value); }

    [Setting("Show moon", SettingOrigin.Game, "Draws the game's moon sprite in the sky.")]
    public bool ShowMoon { get => _showMoon; set => Set(ref _showMoon, value); }

    [Setting("Moon phase", SettingOrigin.Game, "Which of the game's moon phase textures is drawn.", Min = 0, Max = 7)]
    public int MoonPhase { get => _moonPhase; set => Set(ref _moonPhase, value); }

    [Setting("Sun radius", SettingOrigin.Game, "The sun sprite's angular radius in degrees (the game's sun size).", Min = 0, Max = 20)]
    public float SunAngularRadiusDegrees { get => _sunRadius; set => Set(ref _sunRadius, value); }

    [Setting("Moon radius", SettingOrigin.Game, "The moon sprite's angular radius in degrees (the game's moon size).", Min = 0, Max = 20)]
    public float MoonAngularRadiusDegrees { get => _moonRadius; set => Set(ref _moonRadius, value); }

    [Setting("Sun sprite intensity", SettingOrigin.User, "Scales the sun sprite's brightness; 1 is the game's.", Min = 0, Max = 16)]
    public float SunSpriteIntensity { get => _sunSprite; set => Set(ref _sunSprite, value); }

    [Setting("Moon sprite intensity", SettingOrigin.User, "Scales the moon sprite's brightness; 1 is the game's.", Min = 0, Max = 16)]
    public float MoonSpriteIntensity { get => _moonSprite; set => Set(ref _moonSprite, value); }

    [Setting("Moon elevation", SettingOrigin.User, "The moon's height above the horizon in radians.", Min = -1.6, Max = 1.6)]
    public float MoonElevation { get => _moonElevation; set => Set(ref _moonElevation, value); }

    [Setting("Moon azimuth", SettingOrigin.User, "The moon's compass direction in radians.", Min = -3.2, Max = 6.3)]
    public float MoonAzimuth { get => _moonAzimuth; set => Set(ref _moonAzimuth, value); }

    [Setting("Cloud brightness", SettingOrigin.User, "Scales the clouds' brightness; 1 is the game's.", Min = 0, Max = 8)]
    public float CloudBrightness { get => _cloudBrightness; set => Set(ref _cloudBrightness, value); }

    [Setting("Animate clouds", SettingOrigin.Game, "Moves the clouds with the clock, as the game does.")]
    public bool AnimateClouds { get => _animateClouds; set => Set(ref _animateClouds, value); }

    [Setting("Cloud seconds", SettingOrigin.Debug, "The time the clouds stand at, in seconds, for a picture that takes longer to draw than it lasts; empty runs them on the wall clock.")]
    public float? CloudSeconds { get => _cloudSeconds; set => Set(ref _cloudSeconds, value); }

    [Setting("Cloud fade", SettingOrigin.User, "KingRenderingSharp's own distance fade of the cloud dome, which the game's has never shown here.")]
    public CloudFadeSettings CloudFade { get => _cloudFade; set => Set(ref _cloudFade, value); }

    [Setting("Cloud weather set", SettingOrigin.Game, "Which of the game's cloud weathers (the PrequelCwCloud file number, 0 to 2) the layers look like.", Min = 0, Max = 2)]
    public int CloudWeatherSet { get => _cloudWeather; set => Set(ref _cloudWeather, value); }

    [Setting("Cloud wind", SettingOrigin.Game, "The unit wind the clouds scroll along; the default is the one a capture of the game's cloud draw implies.")]
    public Vector2 CloudWind { get => _cloudWind; set => Set(ref _cloudWind, value); }

    [Setting("Cloud layer 0", SettingOrigin.Game, "Draws the first of the game's three cloud layers, still subject to the weather leaving it invisible.")]
    public bool CloudLayer0Enabled { get => _cloudLayers[0]; set => SetLayer(0, value); }

    [Setting("Cloud layer 1", SettingOrigin.Game, "Draws the second of the game's three cloud layers, still subject to the weather leaving it invisible.")]
    public bool CloudLayer1Enabled { get => _cloudLayers[1]; set => SetLayer(1, value); }

    [Setting("Cloud layer 2", SettingOrigin.Game, "Draws the third of the game's three cloud layers, still subject to the weather leaving it invisible.")]
    public bool CloudLayer2Enabled { get => _cloudLayers[2]; set => SetLayer(2, value); }

    internal bool IsCloudLayerEnabled(int layer) => _cloudLayers[layer];

    void SetLayer(int layer, bool enabled)
    {
        if (_cloudLayers[layer] == enabled)
            return;
        _cloudLayers[layer] = enabled;
        Touch();
    }
}
