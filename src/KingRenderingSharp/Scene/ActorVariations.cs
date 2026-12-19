using KingRenderingSharp.Core.Rom;

namespace KingRenderingSharp.Scene;

/// <summary>Finds the model animations an actor's own files pick for it, for a host that has a romfs open and does not go through a preparer.</summary>
public static class ActorVariations
{
    /// <summary>The actor with the clips its files hold. Reads the romfs; safe on any thread.</summary>
    public static PreparedActor Prepare(IRomAccess rom, string actorName, string modelName) =>
        new(actorName, modelName, [.. ActorVariationFiles.ClipsOf(rom, actorName).Select(c => new HeldClip(c.Clip, c.Frame))]);
}
