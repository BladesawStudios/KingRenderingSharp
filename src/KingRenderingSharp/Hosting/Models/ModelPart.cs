using System.Numerics;
using KingRenderingSharp.Content.Animation.Posing;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.Hosting.Models;

/// <summary>One of the models a <see cref="ModelView"/> draws, with its own pose and hidden materials.</summary>
/// <remarks>The models of one file stand at the same origin and may share the names of their materials and shapes, so each takes its own.</remarks>
public sealed class ModelPart
{
    HashSet<string> _hidden = new(StringComparer.Ordinal);

    internal ModelPart(string name, RenderActor actor) => (Name, Actor) = (name, actor);

    /// <summary>The model's name in its file, or what the view was opened as when the file holds one.</summary>
    public string Name { get; }

    public LoadedModel Model => Actor.Model;

    public (Vector3 Min, Vector3 Max) Bounds => (Model.BoundsMin, Model.BoundsMax);

    internal RenderActor Actor { get; }

    // Counts the changes of what is hidden, so the view knows its last picture is out of date.
    internal int Version { get; private set; }

    /// <summary>Draws in this pose from now on, or as the model was prepared for null.</summary>
    public void Pose(ModelPose? pose) => Actor.SetPose(pose);

    /// <summary>Leaves these materials out from now on, and no others.</summary>
    public void Hide(IEnumerable<string> materials)
    {
        if (_hidden.SetEquals(materials))
            return;
        _hidden = new(materials, StringComparer.Ordinal);
        Version++;
    }

    internal bool Hides(string material) => _hidden.Contains(material);
}
