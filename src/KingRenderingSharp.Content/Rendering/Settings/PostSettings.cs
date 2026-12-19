namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>The grade and the lens effects applied to a finished frame.</summary>
public sealed class PostSettings : SettingsGroup
{
    float _bloom = 1f, _saturation = 1f, _flareThreshold = 60f, _flareSpacing = 0.32f, _flareHalo = 0.28f, _flareIntensity = 0.35f;
    bool _flare = true, _flareSkyOnly = true;

    [Setting("Bloom intensity", SettingOrigin.User, "Scales the bloom added to the frame; 1 is the game's.", Min = 0, Max = 8)]
    public float BloomIntensity { get => _bloom; set => Set(ref _bloom, value); }

    [Setting("Saturation", SettingOrigin.User, "Multiplies the palette's colour correction; 1 is the game's.", Min = 0, Max = 2)]
    public float Saturation { get => _saturation; set => Set(ref _saturation, value); }

    [Setting("Lens flare", SettingOrigin.Game, "Whether a bright source draws the game's ghosts and halo (its lens flare pass).")]
    public bool LensFlare { get => _flare; set => Set(ref _flare, value); }

    [Setting("Flare threshold", SettingOrigin.Game, "The brightness a source needs to flare; the game's pass uses 60.", Min = 0, Max = 1000)]
    public float LensFlareThreshold { get => _flareThreshold; set => Set(ref _flareThreshold, value); }

    [Setting("Flare sky only", SettingOrigin.Game, "Whether only the sun and moon flare, as the game's pass has it.")]
    public bool LensFlareSkyOnly { get => _flareSkyOnly; set => Set(ref _flareSkyOnly, value); }

    [Setting("Flare ghost spacing", SettingOrigin.Game, "The spacing of the ghosts along the line through the screen's centre; the game's pass uses 0.32.", Min = 0, Max = 1)]
    public float LensFlareGhostSpacing { get => _flareSpacing; set => Set(ref _flareSpacing, value); }

    [Setting("Flare halo radius", SettingOrigin.Game, "The halo's radius as a share of the screen; the game's pass uses 0.28.", Min = 0, Max = 1)]
    public float LensFlareHaloRadius { get => _flareHalo; set => Set(ref _flareHalo, value); }

    [Setting("Flare intensity", SettingOrigin.Game, "How strongly the flare is added; the game's pass uses 0.35.", Min = 0, Max = 4)]
    public float LensFlareIntensity { get => _flareIntensity; set => Set(ref _flareIntensity, value); }
}
