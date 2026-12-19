namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>Where a setting's value comes from, which decides what its default must be.</summary>
public enum SettingOrigin
{
    /// <summary>A value the game has, exposed so it can be changed; the default is the game's, and the description names where it comes from.</summary>
    Game,
    /// <summary>A look control the game does not have; the default leaves the game's picture alone.</summary>
    User,
    /// <summary>For finding what a frame is doing, not for a picture.</summary>
    Debug,
    /// <summary>Trades quality or memory for speed, with no change to the game's look at its default.</summary>
    Performance,
}

/// <summary>Describes one setting for a settings panel, the bench's <c>--set</c> and the documentation.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SettingAttribute(string label, SettingOrigin origin, string description) : Attribute
{
    public string Label { get; } = label;
    public SettingOrigin Origin { get; } = origin;
    public string Description { get; } = description;
    public double Min { get; init; } = double.NaN;
    public double Max { get; init; } = double.NaN;
}
