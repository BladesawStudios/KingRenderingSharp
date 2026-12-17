using System.Numerics;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Graphics.Data;
using KingRenderingSharp.Content.Graphics.Ubos;
using KingRenderingSharp.Graph.Pipeline.Frame;

namespace KingRenderingSharp.Graph.Pipeline.Drawing;

/// <summary>Each placed actor's blocks, kept by its place among the frame's actors and built again only when the actor has moved or changed pose.</summary>
/// <remarks>The place is also part of each block's key, so every actor has buffers of its own and moving the draws from one to the next uploads nothing.</remarks>
internal sealed class ActorBlockCache(IGameProfile profile)
{
    readonly List<Entry?> _entries = [];

    // Lets go of the places past the frame's actors, and so of the models that stood there.
    public void Trim(int actors)
    {
        if (_entries.Count > actors)
            _entries.RemoveRange(actors, _entries.Count - actors);
    }

    public IReadOnlyList<Ubo> For(ActorRenderInput actor, int index)
    {
        while (_entries.Count <= index)
            _entries.Add(null);
        if (_entries[index] is { } held && held.Matches(actor))
            return held.Blocks;

        var built = profile.Actor(new SkinningData(actor.ModelMatrixRows, actor.Model.Skeleton, actor.BoneWorldMatrices));
        var blocks = built.Select(b => new Ubo($"{b.Key}#{index}", b.Spec, b.Bytes)).ToArray();
        _entries[index] = new Entry(actor.Model, [.. actor.ModelMatrixRows], actor.BoneWorldMatrices?.ToArray(), blocks);
        return blocks;
    }

    sealed record Entry(LoadedModel Model, Vector4[] Rows, Matrix4x4[]? Bones, Ubo[] Blocks)
    {
        public bool Matches(ActorRenderInput actor) => ReferenceEquals(Model, actor.Model) && Rows.AsSpan().SequenceEqual(actor.ModelMatrixRows)
            && (Bones is null) == (actor.BoneWorldMatrices is null) && Bones.AsSpan().SequenceEqual(actor.BoneWorldMatrices);
    }
}