using KingRenderingSharp.Content.Rendering.Settings;
using System.Numerics;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Core.Imaging;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Hosting.Views;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.TestBench;

/// <summary>Crowds of one actor, and how much their picture changes when everything moves together by a fraction of a texel, which only shadows that crawl or flicker can cause.</summary>
static class MotionBench
{
    // A channel has to change by more than this for a pixel to count.
    const int Threshold = 12;

    // More copies of the first actor, in rows behind and beside it, sharing its model.
    public static List<RenderActor> AddCrowd(KingRenderer renderer, int count, float spacing)
    {
        var first = renderer.Scene.Actors[0];
        var added = new List<RenderActor>();
        int across = (int)MathF.Ceiling(MathF.Sqrt(count));
        for (int i = 1; i < count; i++)
        {
            var actor = new RenderActor
            {
                Model = first.Model, ModelName = first.ModelName, Name = first.Name,
                Position = first.Position + new Vector3((i % across - across / 2) * spacing, 0f, -(i / across) * spacing),
            };
            renderer.Scene.AddActor(actor);
            added.Add(actor);
        }
        return added;
    }

    public static void SetShadowMaps(KingRenderer renderer, string mode)
    {
        foreach (var actor in renderer.Scene.Actors)
            actor.ShadowMap = Enum.Parse<ActorShadowMap>(mode, ignoreCase: true);
    }

    // Each frame the animation advances and the picture is taken twice, the second time with everything moved by a step, so what differs is the step alone.
    public static void Report(KingRenderer renderer, Camera camera, int size, int frames, Vector3 step, IReadOnlyList<RenderActor> floor, bool follow, SceneViewMode measure, string? map)
    {
        byte[] Picture()
        {
            renderer.Render(camera, size, size, 1f / 60f);
            return renderer.Diagnostics.ReadOutputRgba8();
        }

        var characters = renderer.Scene.Actors.Except(floor).ToList();
        static void Move(IEnumerable<RenderActor> actors, Vector3 by)
        {
            foreach (var actor in actors)
                actor.Position += by;
        }

        // The pixels some actors cover: those that change when they are taken away.
        HashSet<int> Covered(IReadOnlyList<RenderActor> actors)
        {
            var away = new Vector3(0f, 1000f, 0f);
            var with = Picture();
            Move(actors, away);
            var without = Picture();
            Move(actors, -away);
            return Enumerable.Range(0, size * size).Where(i => Differs(with, without, i)).ToHashSet();
        }

        var onCharacters = Covered(characters);
        var onFloor = Covered(floor);
        onFloor.ExceptWith(onCharacters);
        // The pixels are found in the finished picture and compared in the buffer asked for.
        renderer.Diagnostics.Mode = measure;

        var changes = new List<(int Characters, int Floor)>();
        // Every pixel that ever changed, red over the dimmed picture, to show where.
        var changed = new bool[size * size];
        var picture = Picture();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int frame = 0; frame < frames; frame++)
        {
            renderer.Advance(1f / 30f);
            var before = Picture();
            Move(renderer.Scene.Actors, step);
            camera.Eye += step;
            camera.Target += step;
            if (follow)
                renderer.Settings.Shadows.Cascades = renderer.Settings.Shadows.Cascades?.Select(f => f with { Center = f.Center + step }).ToArray();
            var after = Picture();
            changes.Add((onCharacters.Count(i => Differs(before, after, i)), onFloor.Count(i => Differs(before, after, i))));
            for (int i = 0; i < changed.Length; i++)
                changed[i] |= Differs(before, after, i);
        }
        if (map is not null)
        {
            for (int i = 0; i < changed.Length; i++)
                (picture[i * 4], picture[i * 4 + 1], picture[i * 4 + 2], picture[i * 4 + 3]) = changed[i]
                    ? ((byte)255, (byte)0, (byte)0, (byte)255)
                    : ((byte)(picture[i * 4] / 2), (byte)(picture[i * 4 + 1] / 2), (byte)(picture[i * 4 + 2] / 2), (byte)255);
            PngWriter.WriteRgba(map, size, size, picture);
        }
        Console.WriteLine($"motion: {characters.Count} characters on {onCharacters.Count} pixels changed per step mean {changes.Average(c => c.Characters):F1} worst {changes.Max(c => c.Characters)}; " +
            $"floor on {onFloor.Count} pixels mean {changes.Average(c => c.Floor):F1} worst {changes.Max(c => c.Floor)}; {clock.Elapsed.TotalMilliseconds / frames / 2:F1} ms a frame with readback");
    }

    static bool Differs(byte[] a, byte[] b, int pixel)
    {
        for (int c = pixel * 4; c < pixel * 4 + 3; c++)
            if (Math.Abs(a[c] - b[c]) > Threshold)
                return true;
        return false;
    }
}
