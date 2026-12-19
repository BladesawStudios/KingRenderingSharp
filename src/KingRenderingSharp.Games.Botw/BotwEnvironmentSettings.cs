using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp.Games.Botw;

/// <summary>The settings of Breath of the Wild that Tears of the Kingdom has no counterpart of.</summary>
public sealed class BotwEnvironmentSettings : SettingsGroup
{
    int _debugPreShading = -1;

    [Setting("Debug pre-shading", SettingOrigin.Debug, "Shows one pre-shading buffer instead of the lit frame, to see what the game's passes produce; negative shows the frame.", Min = -1, Max = 16)]
    public int DebugPreShading { get => _debugPreShading; set => Set(ref _debugPreShading, value); }
}
