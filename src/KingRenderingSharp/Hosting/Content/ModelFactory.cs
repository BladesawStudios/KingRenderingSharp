using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Content.Assets.Loading;
using KingRenderingSharp.Content.Assets.Textures;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Drawing;
using KingRenderingSharp.Graph.Pipeline.Merged;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Content.Shaders;
using KingRenderingSharp.Core.Storage;

namespace KingRenderingSharp.Hosting.Content;

/// <summary>Loads prepared models from a cache into GL objects, on the render thread or on a worker with the vertex arrays left for the render thread.</summary>
internal sealed class ModelFactory(GpuApi gl, ShaderProgramCache programs, KingContent content, ExternalTextures externalTextures,
    SharedTextures sharedTextures, IGameRuntime runtime, MergedDrawing merged, CommonSettings settings)
{
    // What the settings say at the time of a load; one a worker reads is a plain value, taken once.
    bool Corrections => runtime.EnableDecompilerCorrections && settings.Debug.KnownMaterialFixes;

    public LoadedModel Load(string resolvedModelName)
    {
        using var _ = GLHostState.Enter(gl);
        return NewLoader(deferVertexArrays: false).Load(content.OpenModel(resolvedModelName), Corrections);
    }

    // Every model the name asks for that has something to draw.
    public IReadOnlyList<(string Name, LoadedModel Model)> LoadEach(string resolvedModelName)
    {
        using var _ = GLHostState.Enter(gl);
        return NewLoader(deferVertexArrays: false).LoadEach(content.OpenModels(resolvedModelName), Corrections);
    }

    // Safe off the render thread: the instanced programs are linked here and the vertex arrays wait for the render thread to create them.
    public LoadedModel LoadOnWorker(string resolvedModelName)
    {
        var model = NewLoader(deferVertexArrays: true).Load(content.OpenModel(resolvedModelName), Corrections);
        foreach (var shape in model.Shapes)
            ActorDrawGroup.EnsureInstancedPrograms(programs, shape);
        merged.Prepare(model);
        gl.Finish();
        return model;
    }

    ModelLoader NewLoader(bool deferVertexArrays) =>
        new(gl, programs, externalTextures)
        {
            CompactVertices = settings.Performance.CompactModelVertices,
            TextureMaxSize = settings.Performance.TextureMaxSize,
            SharedTextures = sharedTextures,
            DeferVertexArrays = deferVertexArrays,
        };
}
