using KingRenderingSharp.Games.Totk.Atmosphere.Clouds;
using KingRenderingSharp.Games.Totk.Atmosphere.Palettes;
using KingRenderingSharp.Games.Totk.Gloom;
using KingRenderingSharp.Games.Totk.Terrain;
using KingRenderingSharp.Core.Logging;
using KingRenderingSharp.Core.Rom;

namespace KingRenderingSharp.Games.Totk.Atmosphere;

/// <summary>
/// The world data a frame is lit by that comes from the romfs rather than a model: the environment palettes, the sky and cloud
/// postfx baseline, the final colour grade, and the sky LUT.
/// </summary>
internal sealed class RenderEnvironment
{
    public EnvPaletteLibrary Palettes { get; private set; } = EnvPaletteLibrary.Empty();

    public SkyPostFx SkyPostFx { get; private set; } = SkyPostFx.Default;

    public EnvPaletteStatic PaletteStatic { get; private set; } = EnvPaletteStatic.Default;

    public CloudPostFx CloudPostFx { get; private set; } = CloudPostFx.Default;

    public CloudWeather CloudWeather { get; private set; } = CloudWeather.Empty;

    public HdrComposeParam HdrCompose { get; private set; } = HdrComposeParam.Default;

    public DungeonEntranceParam DungeonEntrance { get; private set; } = DungeonEntranceParam.Default;

    public DemoShotLibrary Shots { get; private set; } = new();

    // The overrides already warned of, so a frame loop does not repeat one.
    readonly HashSet<string> _reported = [];

    public void LoadFrom(IRomAccess? rom)
    {
        HdrCompose = HdrComposeParam.Load(rom);
        DungeonEntrance = DungeonEntranceParam.Load(rom);
        Palettes = EnvPaletteLibrary.Load(rom);
        Shots = DemoShotLibrary.Load(rom);
        PaletteStatic = EnvPaletteStatic.Load(rom);
        (SkyPostFx, CloudPostFx) = SkyPostFxLibrary.Load(rom);
        SkyPostFx = SkyPostFx.With(PaletteStatic);
        CloudWeather = CloudWeather.Load(rom);
    }

    public TotkEnvironment Resolve(TotkEnvironmentSettings settings, ITerrainHost? terrain = null, IGloomSource? gloom = null)
    {
        var palette = Palettes.Get(settings.PaletteName);
        var shot = Shots.Get(settings.ShotName);
        if (shot is not null)
            palette = shot.ApplyFog(palette);
        if (settings.PaletteOverrides.Count > 0)
        {
            foreach (string key in palette.UnknownKeys(settings.PaletteOverrides.Values).Where(k => _reported.Add($"{palette.Name}|{k}")))
                Log.Warning($"Palette override '{key}' is not a field of palette '{palette.Name}'; it is kept but nothing reads it unless the game does.");
            palette = palette.With(settings.PaletteOverrides.Values);
        }
        return new(palette, SkyPostFx, CloudPostFx, terrain, settings, CloudWeather, HdrCompose, DungeonEntrance, gloom, shot, PaletteStatic);
    }


    public static RenderEnvironment Load(IRomAccess? rom)
    {
        var environment = new RenderEnvironment();
        environment.LoadFrom(rom);
        return environment;
    }
}
