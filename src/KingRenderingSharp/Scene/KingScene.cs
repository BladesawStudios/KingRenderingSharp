using System.Numerics;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Effects;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Hosting.Content;

namespace KingRenderingSharp.Scene;

/// <summary>What a renderer draws: the placed actors, the instance batches and the particle effects, with the models they are made of.</summary>
/// <remarks>
/// Every method needs the GL context current on the calling thread, except <see cref="LoadModelOnWorker"/>. A change to the scene tells the pipeline, so a host never does.
/// </remarks>
public sealed class KingScene : IDisposable
{
    readonly GpuApi _gl;
    readonly DeferredPipeline _pipeline;
    readonly ModelFactory _models;
    readonly List<RenderActor> _actors = [];
    readonly List<InstanceBatch> _instances = [];
    readonly Func<string, string, PreparedActor>? _variations;

    internal KingScene(GpuApi gl, DeferredPipeline pipeline, ModelFactory models, SceneEffects effects, Func<string, string, PreparedActor>? variations)
    {
        _gl = gl;
        _pipeline = pipeline;
        _models = models;
        Effects = effects;
        _variations = variations;
    }

    /// <summary>The particle effects playing in the scene.</summary>
    public SceneEffects Effects { get; }

    public IReadOnlyList<RenderActor> Actors => _actors;

    public IReadOnlyList<InstanceBatch> Instances => _instances;

    public LoadedModel LoadModel(string resolvedModelName) => _models.Load(resolvedModelName);

    /// <summary>Loads a model off the render thread, its vertex arrays left for the render thread to create.</summary>
    public LoadedModel LoadModelOnWorker(string resolvedModelName) => _models.LoadOnWorker(resolvedModelName);

    internal IReadOnlyList<(string Name, LoadedModel Model)> LoadEachModel(string resolvedModelName) => _models.LoadEach(resolvedModelName);

    public RenderActor AddActor(string resolvedModelName)
    {
        var actor = new RenderActor { Model = LoadModel(resolvedModelName), ModelName = resolvedModelName, Name = resolvedModelName };
        AddActor(actor);
        return actor;
    }

    /// <summary>Adds the actor and holds the clips its own files pick for it, such as a cutscene actor's face textures.</summary>
    public RenderActor AddActor(PreparedActor prepared)
    {
        var actor = new RenderActor { Model = LoadModel(prepared.ModelName), ModelName = prepared.ModelName, Name = prepared.ActorName };
        foreach (var clip in prepared.Variations)
            actor.HoldClip(clip.Name, clip.Frame);
        AddActor(actor);
        return actor;
    }

    /// <summary>Adds an actor by its name and the model it was prepared as, with the variations its files pick; a renderer made without a romfs adds it plain.</summary>
    public RenderActor AddActor(string actorName, string modelName) => AddActor(_variations?.Invoke(actorName, modelName) ?? new PreparedActor(actorName, modelName, []));

    public void AddActor(RenderActor actor)
    {
        _actors.Add(actor);
        SceneChanged();
    }

    public void RemoveActor(RenderActor actor, bool dispose = true)
    {
        if (!_actors.Remove(actor))
            return;
        SceneChanged();
        if (dispose)
        {
            using var _ = GLHostState.Enter(_gl);
            actor.Dispose();
        }
    }

    public void ClearActors(bool dispose = true)
    {
        var all = _actors.ToList();
        _actors.Clear();
        SceneChanged();
        if (dispose)
        {
            using var _ = GLHostState.Enter(_gl);
            foreach (var a in all)
                a.Dispose();
        }
    }

    public InstanceBatch AddInstances(LoadedModel model, IReadOnlyList<Vector4[]> placements, bool updateScene = true)
    {
        using var _ = GLHostState.Enter(_gl);
        var batch = new InstanceBatch(_gl, model, placements);
        // Linked now, while the host is loading: a link that misses the program binary cache costs 100-500 ms and would hitch the first visible frame.
        foreach (var shape in model.Shapes)
            ActorDrawGroup.EnsureInstancedPrograms(_pipeline.Programs, shape);
        _pipeline.Drawer.Merged.Prepare(batch);
        _instances.Add(batch);
        if (updateScene)
            SceneChanged();
        return batch;
    }

    public void RemoveInstances(InstanceBatch batch, bool disposeModel = true)
    {
        if (!_instances.Remove(batch))
            return;
        SceneChanged();
        using var _ = GLHostState.Enter(_gl);
        batch.Dispose();
        if (disposeModel)
            DisposeModelIfUnused(batch.Model);
    }

    public void ClearInstances()
    {
        var all = _instances.ToList();
        _instances.Clear();
        SceneChanged();
        using var _ = GLHostState.Enter(_gl);
        foreach (var batch in all)
            batch.Dispose();
        foreach (var model in all.Select(b => b.Model).Distinct())
            DisposeModelIfUnused(model);
    }

    /// <summary>Tells the pipeline which models are in the scene and that the shadows drawn of it are stale.</summary>
    internal void SceneChanged()
    {
        using var _ = GLHostState.Enter(_gl);
        _pipeline.SetScene(_actors.Select(a => a.Model).Concat(_instances.Select(b => b.Model)).Distinct().ToList());
        _pipeline.InvalidateShadowCache();
    }

    /// <summary>Steps the actors' animations and the effects; true when anything moved.</summary>
    internal bool Advance(float deltaSeconds)
    {
        bool moved = false;
        foreach (var actor in _actors)
            moved |= actor.AdvanceAnimation(deltaSeconds);
        moved |= Effects.Advance(deltaSeconds);
        return moved;
    }

    void DisposeModelIfUnused(LoadedModel model)
    {
        if (!_instances.Any(b => ReferenceEquals(b.Model, model)) && !_actors.Any(a => ReferenceEquals(a.Model, model)))
            model.Dispose();
    }

    public void Dispose()
    {
        foreach (var actor in _actors)
            actor.Dispose();
        _actors.Clear();
        foreach (var batch in _instances)
            batch.Dispose();
        foreach (var model in _instances.Select(b => b.Model).Distinct())
            model.Dispose();
        _instances.Clear();
        Effects.Dispose();
    }
}
