using System.Numerics;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline;
using PtclSharp.Rendering.Drawing;
using PtclSharp.Rendering.Lighting;
using PtclSharp.Simulation.Runtime;

namespace KingRenderingSharp.Effects;

/// <summary>The particle effects playing in a scene, simulated at the game's frame rate and drawn in its forward pass.</summary>
public sealed class SceneEffects : ISceneEffects, IDisposable
{
    const float FramesPerSecond = 30f;
    const int MostFramesPerAdvance = 8;

    readonly GpuApi _gl;
    readonly CacheLayout _cache;
    readonly EffectSystem _system = new();
    readonly Dictionary<string, LoadedEffect> _loaded = [];
    readonly List<EffectInstance> _instances = [];
    SurroundingEffects? _around;
    ParticleRenderer? _renderer;
    float _pending;

    internal SceneEffects(GpuApi gl, CacheLayout cache)
    {
        _gl = gl;
        _cache = cache;
        _system.Primitives = id => _loaded.Values.Select(effect => effect.Pack.Primitive(id)).FirstOrDefault(points => points is not null);
    }

    public IReadOnlyList<EffectInstance> Instances => _instances;

    /// <summary>Keeps sets of a prepared effect file playing around a point; nothing when the file has not been prepared.</summary>
    internal void Surround(string effect, IReadOnlyList<string> sets, Vector3 at)
    {
        if (!_loaded.ContainsKey(effect) && !File.Exists(_cache.EffectPack(effect)))
            return;
        _around ??= new SurroundingEffects(_system);
        _around.Follow(Load(effect), sets, at);
    }

    internal void ClearSurroundings() => _around?.Clear();

    LoadedEffect Load(string effect) =>
        _loaded.TryGetValue(effect, out LoadedEffect? loaded) ? loaded : _loaded[effect] = new LoadedEffect(effect, _cache.EffectPack(effect));

    /// <summary>What could not be loaded or drawn.</summary>
    public IEnumerable<string> Messages =>
        _loaded.Values.SelectMany(effect => effect.Assets?.Messages ?? effect.Pack.Messages).Concat(_renderer?.Warnings ?? []).Distinct();

    /// <summary>How many particles the last frame drew.</summary>
    public int ParticlesDrawn => _renderer?.ParticlesDrawn ?? 0;

    /// <summary>Starts an emitter set of a prepared effect file.</summary>
    public EffectInstance Spawn(string effect, string set, Matrix4x4 transform)
    {
        var instance = new EffectInstance(effect, _system.CreateEmitterSet(Load(effect).Set(set)));
        instance.Transform = transform;
        _instances.Add(instance);
        return instance;
    }

    public void Remove(EffectInstance instance)
    {
        if (_instances.Remove(instance))
            _system.Kill(instance.Set);
    }

    public void Clear()
    {
        _instances.Clear();
        _system.KillAll();
    }

    // The surroundings keep the same clock but do not count as movement, so a host that redraws only on change stays still.
    internal bool Advance(float seconds)
    {
        if (_instances.Count == 0 && _around is not { Instances.Count: > 0 })
            return false;
        _pending += seconds * FramesPerSecond;
        int frames = Math.Min((int)_pending, MostFramesPerAdvance);
        // A host that stalled does not owe the effects the whole gap.
        _pending = frames == MostFramesPerAdvance ? 0f : _pending - frames;
        _around?.Advance(frames);
        for (int i = 0; i < frames; i++)
            _system.Calculate(1f);
        foreach (EffectInstance finished in _instances.Where(instance => !instance.IsAlive).ToList())
            Remove(finished);
        return frames > 0 && _instances.Count > 0;
    }

    bool ISceneEffects.HasDraws => _instances.Count > 0 || _around is { Instances.Count: > 0 };

    void ISceneEffects.Draw(in SceneEffectView view)
    {
        using var state = GLHostState.Enter(_gl);
        _renderer ??= new ParticleRenderer(_gl.Native);
        _renderer.Environment.SunDirection = view.SunWorld;
        _renderer.Environment.SunColor = view.SunColor;
        _renderer.Environment.Ambient = view.Ambient;
        _renderer.Environment.SkyLight = view.SkyLight is { } sky ? new SkyLightColors(sky.Zenith, sky.Nadir, sky.Above, sky.Below) : null;
        _renderer.EnvironmentCube = view.EnvironmentCube;
        _renderer.Begin(new ParticleView
        {
            View = view.Camera.View,
            Projection = view.Camera.Proj,
            Near = view.Camera.Near,
            Far = view.Camera.Far,
            Width = view.Width,
            Height = view.Height,
            SceneLinearDepth = view.LinearDepth,
            SceneDepthScale = view.Camera.Far - view.Camera.Near,
            SceneDepthOffset = view.Camera.Near,
        });
        foreach (EffectInstance instance in (_around?.Instances ?? []).Concat(_instances))
        {
            LoadedEffect effect = _loaded[instance.Effect];
            effect.Assets ??= _renderer.Load(effect.Pack);
            _renderer.DrawSet(instance.Set, effect.Assets);
        }
        _renderer.Prune(_system.Sets.SelectMany(set => set.AllEmitters).Concat(_around?.Emitters ?? []));
        _renderer.End();
    }

    public void Dispose()
    {
        Clear();
        _around?.Clear();
        foreach (LoadedEffect effect in _loaded.Values)
            effect.Dispose();
        _loaded.Clear();
        _renderer?.Dispose();
    }
}
