using System.Numerics;
using KingRenderingSharp.Content.Graphics.Data;

namespace KingRenderingSharp.Graph.Pipeline;

/// <summary>What one forward pass hands to effects: the camera, the scene's linear depth and the light.</summary>
internal readonly record struct SceneEffectView(
    CameraData Camera, uint LinearDepth, int Width, int Height, Vector3 SunWorld, Vector3 SunColor, Vector3 Ambient, uint EnvironmentCube,
    SceneSkyLight? SkyLight);

/// <summary>Things a renderer of their own draws into the scene after the blended materials.</summary>
/// <remarks>The scene target is bound with the G-buffer's depth, in the game's upper-left orientation.</remarks>
internal interface ISceneEffects
{
    bool HasDraws { get; }

    void Draw(in SceneEffectView view);
}
