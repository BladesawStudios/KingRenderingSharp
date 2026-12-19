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

    [Setting("Flare threshold", SettingOrigin.User, "The brightness a source needs to flare, in this renderer's units.", Min = 0, Max = 1000)]
    public float LensFlareThreshold { get => _flareThreshold; set => Set(ref _flareThreshold, value); }

    [Setting("Flare sky only", SettingOrigin.User, "Whether only the sun and moon flare.")]
    public bool LensFlareSkyOnly { get => _flareSkyOnly; set => Set(ref _flareSkyOnly, value); }

    [Setting("Flare ghost spacing", SettingOrigin.User, "The spacing of the ghosts along the line through the screen's centre.", Min = 0, Max = 1)]
    public float LensFlareGhostSpacing { get => _flareSpacing; set => Set(ref _flareSpacing, value); }

    [Setting("Flare halo radius", SettingOrigin.User, "The halo's radius as a share of the screen.", Min = 0, Max = 1)]
    public float LensFlareHaloRadius { get => _flareHalo; set => Set(ref _flareHalo, value); }

    [Setting("Flare intensity", SettingOrigin.User, "How strongly the flare is added.", Min = 0, Max = 4)]
    public float LensFlareIntensity { get => _flareIntensity; set => Set(ref _flareIntensity, value); }
}
