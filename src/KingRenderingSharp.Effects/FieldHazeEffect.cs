namespace KingRenderingSharp.Effects;

/// <summary>TotK's field haze: seven shells of sprites around the camera, each an emitter set of the game's <c>static</c> effect file.</summary>
public static class FieldHazeEffect
{
    public const string File = "static";

    public static IReadOnlyList<string> Sets { get; } =
        ["Env_FieldHaze_Interaction_Lv01", "FieldHaze_Lv02", "FieldHaze_Lv03", "FieldHaze_Lv04", "FieldHaze_Lv05", "FieldHaze_Lv06", "FieldHaze_Lv07"];
}
