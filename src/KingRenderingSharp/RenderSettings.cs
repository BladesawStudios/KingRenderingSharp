using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Games.Botw;
using KingRenderingSharp.Games.Totk.Atmosphere;

namespace KingRenderingSharp;

/// <summary>Everything a host can change about how a renderer draws, grouped by what a user thinks about; a change takes effect on the next frame.</summary>
/// <remarks>The settings of the game the renderer was made for are present and the other game's are null.</remarks>
public sealed partial class RenderSettings : CommonSettings
{
    internal RenderSettings(TotkEnvironmentSettings? totk, BotwEnvironmentSettings? botw) => (Totk, Botw) = (totk, botw);

    /// <summary>What only Tears of the Kingdom has: palette, shot, sky, clouds, haze and gloom.</summary>
    public TotkEnvironmentSettings? Totk { get; }

    /// <summary>What only Breath of the Wild has.</summary>
    public BotwEnvironmentSettings? Botw { get; }
}
