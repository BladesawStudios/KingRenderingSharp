namespace KingRenderingSharp.Graph.Pipeline;

/// <summary>Which shadow map a character reads its sun shadow from.</summary>
public enum ActorShadowMap
{
    /// <summary>A map of its own while it is among the nearest, and the shared cascades otherwise.</summary>
    Automatic,

    /// <summary>The cascades every other thing in the scene reads.</summary>
    Shared,

    /// <summary>A map of its own whenever it is in view.</summary>
    Own,
}
