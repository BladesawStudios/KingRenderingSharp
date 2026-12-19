namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>The shadow maps and what is drawn into them, and the ambient occlusion radius and shadow bias a frame is lit with.</summary>
public sealed class ShadowSettings : SettingsGroup
{
    float _slopeOffset, _filterTexels = 1f, _aoRadius = 0.035f, _bias = 0.0015f;
    int _resolution = 4096, _characterMaps = 64, _characterResolution = 4096;
    bool _characters = true, _exact;

    [Setting("Resolution", SettingOrigin.Game, "The side in texels of each cascade's map; the game's cascades are 4096 (its shadow render target).", Min = 256, Max = 8192)]
    public int Resolution { get => _resolution; set => Set(ref _resolution, value); }

    [Setting("Filter texels", SettingOrigin.User, "How many texels wide the soft edge of a shadow is; 1 is the game's single-tap compare.", Min = 0, Max = 8)]
    public float FilterTexels { get => _filterTexels; set => Set(ref _filterTexels, value); }

    [Setting("Slope offset", SettingOrigin.User, "An added depth offset along the slope of the surface, against acne; 0 is the game's.", Min = 0, Max = 8)]
    public float SlopeOffset { get => _slopeOffset; set => Set(ref _slopeOffset, value); }

    [Setting("Bias", SettingOrigin.User, "The depth bias of the shadow compare, in the scene's units; a host sets it for its framing.", Min = 0, Max = 1)]
    public float Bias { get => _bias; set => Set(ref _bias, value); }

    [Setting("AO radius", SettingOrigin.User, "The ambient occlusion radius, in the scene's units; a host sets it for its framing.", Min = 0, Max = 10)]
    public float AoRadius { get => _aoRadius; set => Set(ref _aoRadius, value); }

    [Setting("Character shadows", SettingOrigin.Game, "Whether characters cast into their own maps, as the game's character shadow pass does.")]
    public bool Characters { get => _characters; set => Set(ref _characters, value); }

    [Setting("Character maps", SettingOrigin.Game, "How many characters get a map of their own, where the game's automatic character shadow count is 64.", Min = 0, Max = 256)]
    public int CharacterMaps { get => _characterMaps; set => Set(ref _characterMaps, value); }

    [Setting("Character resolution", SettingOrigin.Game, "The side in texels of a character's map; the game's is 4096.", Min = 256, Max = 8192)]
    public int CharacterResolution { get => _characterResolution; set => Set(ref _characterResolution, value); }

    [Setting("Exact redraw", SettingOrigin.Debug, "Draws every cascade afresh each frame instead of keeping what has not moved.")]
    public bool Exact { get => _exact; set => Set(ref _exact, value); }
}
