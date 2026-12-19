namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>The settings every game has, which the layers below the facade read; the facade's <c>RenderSettings</c> adds each game's own.</summary>
public class CommonSettings
{
    public LightSettings Light { get; } = new();
    public CameraSettings Camera { get; } = new();
    public ShadowSettings Shadows { get; } = new();
    public PostSettings Post { get; } = new();
    public DebugSettings Debug { get; } = new();
    public PerformanceSettings Performance { get; } = new();

    /// <summary>The groups, in the order a panel lists them.</summary>
    public IEnumerable<(string Name, SettingsGroup Group)> Groups =>
        [(nameof(Light), Light), (nameof(Camera), Camera), (nameof(Shadows), Shadows), (nameof(Post), Post), (nameof(Debug), Debug), (nameof(Performance), Performance)];
}
