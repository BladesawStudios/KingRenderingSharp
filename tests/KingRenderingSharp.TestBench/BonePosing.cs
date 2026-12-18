using System.Numerics;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.TestBench;

/// <summary>Turns named bones on top of the playing clip, to line an actor up with a reference frame whose animation the game does not ship.</summary>
static class BonePosing
{
    // The frame id the clip is evaluated under: one no drawn frame uses.
    const ulong PoseFrame = ulong.MaxValue;

    // Each entry is "<bone>=x,y,z": degrees about the model's own axes, turning the bone and all it carries about the bone's position; three more
    // values, "x,y,z,dx,dy,dz", then move it that far in metres along the model's axes, as a face's corner bones are moved to change an expression.
    public static void Apply(RenderActor actor, string text)
    {
        var bones = actor.Model.Skeleton?.Bones ?? throw new ArgumentException("the model has no skeleton to pose");
        var world = actor.EvaluatePosedSkeleton(0f, PoseFrame) ?? throw new ArgumentException("--bones needs a --clip to turn bones on top of");
        var turns = Parse(text);
        if (turns.Keys.FirstOrDefault(name => bones.All(b => b.Name != name)) is { } unknown)
            throw new ArgumentException($"no bone {unknown}; the model has: {string.Join(", ", bones.Select(b => b.Name))}");

        // What moved each bone from its place in the clip; a child starts from its parent's.
        var moved = new Matrix4x4[world.Length];
        var posed = new Matrix4x4[world.Length];
        for (int i = 0; i < world.Length; i++)
        {
            int parent = bones[i].ParentIndex;
            moved[i] = parent >= 0 && parent < i ? moved[parent] : Matrix4x4.Identity;
            if (turns.TryGetValue(bones[i].Name, out var turn))
            {
                var pivot = Vector3.Transform(world[i].Translation, moved[i]);
                moved[i] *= Matrix4x4.CreateTranslation(-pivot) * turn * Matrix4x4.CreateTranslation(pivot);
            }
            posed[i] = world[i] * moved[i];
        }
        actor.ExternalPose = posed;
    }

    // Where each bone lands in a square image, for measuring a pose against a reference frame.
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

    static Dictionary<string, Matrix4x4> Parse(string text) => text
        .Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(entry => entry.Split('='))
        .ToDictionary(pair => pair[0].Trim(), pair =>
        {
            float[] degrees = pair[1].Split(',').Select(float.Parse).ToArray();
            var turn = Matrix4x4.CreateRotationX(float.DegreesToRadians(degrees[0]))
                * Matrix4x4.CreateRotationY(float.DegreesToRadians(degrees[1]))
                * Matrix4x4.CreateRotationZ(float.DegreesToRadians(degrees[2]));
            return degrees.Length >= 6 ? turn * Matrix4x4.CreateTranslation(degrees[3], degrees[4], degrees[5]) : turn;
        });
}
