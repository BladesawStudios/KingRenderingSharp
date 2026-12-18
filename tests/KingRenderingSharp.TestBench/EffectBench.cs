using System.Numerics;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Hosting.Preparers;

namespace KingRenderingSharp.TestBench;

/// <summary>The bench's <c>--effect file:set;...</c> option: prepares the named emitter sets, plays them and reports what they drew.</summary>
static class EffectBench
{
    public static (string File, string Set)[] Parse(string option) =>
        [.. option.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(item => item.Split(':')).Select(parts => (parts[0], parts[1]))];

    public static async Task PrepareAsync(string romfs, CacheLayout cache, (string File, string Set)[] effects)
    {
        var preparer = new OutOfProcessPreparer();
        foreach (var file in effects.GroupBy(effect => effect.File))
            await preparer.PrepareEffectAsync(romfs, cache, file.Key, [.. file.Select(effect => effect.Set)], Console.WriteLine);
    }

    public static void Play(KingRenderer renderer, (string File, string Set)[] effects, Vector3 at, int frames)
    {
        foreach (var (file, set) in effects)
            renderer.Scene.Effects.Spawn(file, set, Matrix4x4.CreateTranslation(at));
        for (int i = 0; i < frames; i++)
            renderer.Advance(1f / 30f);
    }

    public static void Report(KingRenderer renderer)
    {
        Console.WriteLine($"effects: {renderer.Scene.Effects.Instances.Count} playing, {renderer.Scene.Effects.ParticlesDrawn} particles drawn");
        foreach (string message in renderer.Scene.Effects.Messages.Take(12))
            Console.WriteLine($"effect: {message}");
    }
}
