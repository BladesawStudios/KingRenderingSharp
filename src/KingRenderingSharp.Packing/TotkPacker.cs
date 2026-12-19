using KingRenderingSharp.Core.Rom.Games;
using KingRenderingSharp.Core.Rom;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Games.Totk;

namespace KingRenderingSharp.Packing;

/// <summary>Tears of the Kingdom: the system textures, shaders, deferred passes, terrain water and effects, the field haze the renderer plays itself, and the clips an actor's own files hold.</summary>
sealed class TotkPacker : IGamePacker
{
    public string DeferredModel => "SystemModel.DeferredMain";

    public int ExportSystem(string romfs, SystemFolders layout, Action<string> log) => TotkSystemExporter.Export(romfs, DeferredModel, layout, log);

    public int ExportEffects(string romfs, CacheLayout layout, Action<string> log) =>
        EffectPackExporter.Run(romfs, layout, FieldHaze.File, FieldHaze.Sets, false, log);

    public IReadOnlyList<(string Clip, float Frame)> Variations(string romfs, IReadOnlyList<string>? layers, string actor)
    {
        using var rom = TotkRom.Open(romfs, layers);
        return ActorVariationFiles.ClipsOf(rom, actor);
    }
}
