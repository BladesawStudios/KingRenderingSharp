using System.Numerics;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.TestBench;

/// <summary>Prints where each bone of a posed actor lands in a square image, for measuring a pose against a reference frame.</summary>
static class BonePoints
{
    public static void Print(RenderActor actor, Camera camera, int size)
    {
        var bones = actor.PosedBones() ?? throw new ArgumentException("--bone-points needs a --clip");
        var view = Matrix4x4.CreateLookAt(camera.Eye, camera.Target, Vector3.UnitY);
        float scale = size * 0.5f / MathF.Tan(float.DegreesToRadians(camera.FovDegrees) * 0.5f);
        foreach (var bone in bones)
        {
            var seen = Vector3.Transform(bone.Position, view);
            Console.WriteLine($"bone {bone.Name} < {bone.Parent ?? "-"}: {size * 0.5f - seen.X / seen.Z * scale:F0},{size * 0.5f + seen.Y / seen.Z * scale:F0} at {bone.Position.X:F3},{bone.Position.Y:F3},{bone.Position.Z:F3}");
        }
    }
}
