namespace KingRenderingSharp;

/// <summary>The groups of <see cref="RenderSettings"/> that changed since the renderer last drew a frame, by name; the first frame reports every group.</summary>
public sealed record SettingsChange(IReadOnlyList<string> Groups)
{
    public bool Includes(string group) => Groups.Contains(group);
}
