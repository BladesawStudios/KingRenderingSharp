using System.Numerics;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.TestBench;

/// <summary>Crowds of one actor, and how much their picture changes while they and the camera move together, which only shadows that crawl or flicker can cause.</summary>
static class MotionBench
{
    // A channel has to change by more than this for a pixel to count.
    const int Threshold = 12;

    // More copies of the first actor, in rows behind and beside it, sharing its model.
    public static List<RenderActor> AddCrowd(KingRenderer renderer, int count, float spacing)
    {
        var first = renderer.Actors[0];
        var added = new List<RenderActor>();
        int across = (int)MathF.Ceiling(MathF.Sqrt(count));
        for (int i = 1; i < count; i++)
        {
            var actor = new RenderActor
            {
                Model = first.Model, ModelName = first.ModelName, Name = first.Name,
                Position = first.Position + new Vector3((i % across - across / 2) * spacing, 0f, -(i / across) * spacing),
            };
            renderer.AddActor(actor);
            added.Add(actor);
        }
        return added;
    }

    public static void SetShadowMaps(KingRenderer renderer, string mode)
    {
        foreach (var actor in renderer.Actors)
            actor.ShadowMap = Enum.Parse<ActorShadowMap>(mode, ignoreCase: true);
    }

    public static void Report(KingRenderer renderer, Camera camera, int size, int frames, Vector3 step)
    {
        byte[] Picture()
        {
            renderer.Render(camera, size, size, 1f / 60f);
            return renderer.View.ReadOutputRgba8();
        }

        void Move(Vector3 by)
        {
            foreach (var actor in renderer.Actors)
                actor.Position += by;
        }

        // The pixels the actors cover: those that change when they are taken away.
        var away = new Vector3(0f, 1000f, 0f);
        var with = Picture();
        Move(away);
        var without = Picture();
        Move(-away);
        var covered = Enumerable.Range(0, size * size).Where(i => Differs(with, without, i)).ToArray();

        var previous = Picture();
        var changes = new List<int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int frame = 0; frame < frames; frame++)
        {
            Move(step);
            camera.Eye += step;
            camera.Target += step;
            var next = Picture();
            changes.Add(covered.Count(i => Differs(previous, next, i)));
            previous = next;
        }
        Console.WriteLine($"motion: {renderer.Actors.Count} actors, {covered.Length} pixels, changed per frame mean {changes.Average():F1} worst {changes.Max()}, " +
            $"{clock.Elapsed.TotalMilliseconds / frames:F1} ms a frame with readback");
    }

    static bool Differs(byte[] a, byte[] b, int pixel)
    {
        for (int c = pixel * 4; c < pixel * 4 + 3; c++)
            if (Math.Abs(a[c] - b[c]) > Threshold)
                return true;
        return false;
    }
}
