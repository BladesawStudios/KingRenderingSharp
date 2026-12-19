namespace KingRenderingSharp.Scene;

/// <summary>A model animation an actor's own files hold at a frame, such as the high-resolution face textures of a cutscene actor.</summary>
public sealed record HeldClip(string Name, float Frame);

/// <summary>An actor ready to be added to a scene: its name, the model it was prepared as, and the clips its own files pick for it.</summary>
/// <remarks>Reading the clips needs the romfs, so a host that must keep it off the GL thread builds this on another one with <see cref="ActorVariations.Prepare"/>.</remarks>
public sealed record PreparedActor(string ActorName, string ModelName, IReadOnlyList<HeldClip> Variations);
