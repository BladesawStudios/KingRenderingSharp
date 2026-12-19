using System.Numerics;

namespace KingRenderingSharp.Scene;

/// <summary>A bone of a posed actor: its name, its parent's name, and where it is in the world.</summary>
public readonly record struct ActorBone(string Name, string? Parent, Vector3 Position);
