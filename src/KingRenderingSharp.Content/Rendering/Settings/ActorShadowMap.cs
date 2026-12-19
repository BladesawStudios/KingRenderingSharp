namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>Which shadow map a character reads its sun shadow from; an actor's own choice, or for one left on <see cref="Automatic"/> the scene's <see cref="ShadowSettings.CharacterMap"/>.</summary>
public enum ActorShadowMap
{
    /// <summary>A map of its own while it is among the nearest, and the shared cascades otherwise.</summary>
    Automatic,

    /// <summary>The cascades every other thing in the scene reads.</summary>
    Shared,

    /// <summary>A map of its own whenever it is in view.</summary>
    Own,
}
