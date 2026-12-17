using System.Numerics;

namespace KingRenderingSharp.Graph.Pipeline;

/// <summary>
/// The light colours the game reads from its sky cube: grey ones from straight up and down for particles, coloured ones from 45 degrees
/// above and below the horizon behind the camera for particles, and the same two, softened and tinted, for the characters' ambient.
/// </summary>
internal readonly record struct SceneSkyLight(Vector3 Zenith, Vector3 Nadir, Vector3 Above, Vector3 Below, Vector3 AmbientSky, Vector3 AmbientGround);
