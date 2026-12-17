using System.Numerics;
using KingRenderingSharp.Graph.Pipeline.Passes;

namespace KingRenderingSharp.Graph.Pipeline.Shadows;

/// <summary>A shadow map of one character's own: the world box it serves, and the map laid out as cascades that are all that one map.</summary>
internal sealed record CharacterShadowMap(Vector3 BoxMin, Vector3 BoxMax, ScreenSpaceShadowAndAoPass.CascadeParams Cascades);
