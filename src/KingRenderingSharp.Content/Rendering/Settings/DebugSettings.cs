namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>For finding what a frame is doing.</summary>
public sealed class DebugSettings : SettingsGroup
{
    bool _showGrid = true, _syntheticLightPrePass, _knownMaterialFixes = true;

    [Setting("Show grid", SettingOrigin.Debug, "Draws a reference grid at the floor.")]
    public bool ShowGrid { get => _showGrid; set => Set(ref _showGrid, value); }

    [Setting("Synthetic light pre-pass", SettingOrigin.Debug, "Stands a computed light pass in for the game's own where a model needs one.")]
    public bool SyntheticLightPrePass { get => _syntheticLightPrePass; set => Set(ref _syntheticLightPrePass, value); }

    [Setting("Known material fixes", SettingOrigin.Debug, "Applies the corrections for materials the game's own decompiled programs get wrong; off shows them as decompiled.")]
    public bool KnownMaterialFixes { get => _knownMaterialFixes; set => Set(ref _knownMaterialFixes, value); }
}
