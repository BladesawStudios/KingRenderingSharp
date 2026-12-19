using System.Numerics;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.TestBench;

/// <summary>Prints where each bone of a posed actor lands in a square image, for measuring a pose against a reference frame.</summary>
static class BonePoints
{
    // The frame id the clip is evaluated under: one no drawn frame uses.
    const ulong PoseFrame = ulong.MaxValue;

    public static void Print(RenderActor actor, Camera camera, int size)
    {
        var bones = actor.Model.Skeleton?.Bones ?? throw new ArgumentException("the model has no skeleton");
        var world = actor.EvaluatePosedSkeleton(0f, PoseFrame) ?? throw new ArgumentException("--bone-points needs a --clip");
        var view = Matrix4x4.CreateLookAt(camera.Eye, camera.Target, Vector3.UnitY);
        float scale = size * 0.5f / MathF.Tan(float.DegreesToRadians(camera.FovDegrees) * 0.5f);
        for (int i = 0; i < world.Length; i++)
        {
            var at = world[i].Translation;
            var seen = Vector3.Transform(at, view);
            string parent = bones[i].ParentIndex >= 0 ? bones[bones[i].ParentIndex].Name : "-";
            Console.WriteLine($"bone {bones[i].Name} < {parent}: {size * 0.5f - seen.X / seen.Z * scale:F0},{size * 0.5f + seen.Y / seen.Z * scale:F0} at {at.X:F3},{at.Y:F3},{at.Z:F3}");
        }
    }
}
