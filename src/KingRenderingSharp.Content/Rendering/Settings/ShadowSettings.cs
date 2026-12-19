namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>The shadow maps and what is drawn into them, and the ambient occlusion radius and shadow bias a frame is lit with.</summary>
public sealed class ShadowSettings : SettingsGroup
{
    float _slopeOffset, _filterTexels = 1f, _aoRadius = 0.035f, _bias = 0.0015f;
    int _resolution = 4096, _characterMaps = 64, _characterResolution = 4096;
    bool _characters = true, _exact, _autoFrame;
    ActorShadowMap _characterMap;
    ShadowFocus? _focus;
    IReadOnlyList<ShadowFocus>? _cascades;
    IReadOnlyList<float>? _sliceEnds;

    [Setting("Resolution", SettingOrigin.Performance, "The side in texels of each cascade's map: more keeps the edges of shadows sharp, at the cost of card memory and drawing time.", Min = 256, Max = 8192)]
    public int Resolution { get => _resolution; set => Set(ref _resolution, value); }

    [Setting("Filter texels", SettingOrigin.User, "How many texels wide the soft edge of a shadow is; 1 is the game's single-tap compare.", Min = 0, Max = 8)]
    public float FilterTexels { get => _filterTexels; set => Set(ref _filterTexels, value); }

    [Setting("Slope offset", SettingOrigin.User, "An added depth offset along the slope of the surface, against acne; 0 is the game's.", Min = 0, Max = 8)]
    public float SlopeOffset { get => _slopeOffset; set => Set(ref _slopeOffset, value); }

    [Setting("Bias", SettingOrigin.User, "The depth bias of the shadow compare, in the scene's units; a host sets it for its framing.", Min = 0, Max = 1)]
    public float Bias { get => _bias; set => Set(ref _bias, value); }

    [Setting("AO radius", SettingOrigin.User, "The ambient occlusion radius, in the scene's units; a host sets it for its framing.", Min = 0, Max = 10)]
    public float AoRadius { get => _aoRadius; set => Set(ref _aoRadius, value); }

    [Setting("Auto frame", SettingOrigin.User, "Takes the AO radius and the bias from the size of the scene's actors and instances each frame, as the renderer's own framing does, in place of the two values above, which are then left as they are.")]
    public bool AutoFrame { get => _autoFrame; set => Set(ref _autoFrame, value); }

    [Setting("Character shadows", SettingOrigin.Performance, "Whether characters may have shadow maps of their own, fine enough that their shadows do not crawl as they or the camera move.")]
    public bool Characters { get => _characters; set => Set(ref _characters, value); }

    [Setting("Character map", SettingOrigin.User, "Which map characters read their sun shadow from unless the actor says otherwise: Automatic gives the nearest ones a map of their own, Shared leaves all of them to the global cascades, Own gives every character in view a map of its own.")]
    public ActorShadowMap CharacterMap { get => _characterMap; set => Set(ref _characterMap, value); }

    [Setting("Character maps", SettingOrigin.Performance, "How many characters get a map of their own at once, the nearest first; all of them by default, because one on the shared cascades shimmers as it moves.", Min = 0, Max = 256)]
    public int CharacterMaps { get => _characterMaps; set => Set(ref _characterMaps, value); }

    [Setting("Character resolution", SettingOrigin.Performance, "The side in texels of a character's map while the scene asks for four or fewer; more are each made smaller.", Min = 256, Max = 8192)]
    public int CharacterResolution { get => _characterResolution; set => Set(ref _characterResolution, value); }

    [Setting("Exact redraw", SettingOrigin.Debug, "Draws every cascade afresh each frame instead of keeping what has not moved.")]
    public bool Exact { get => _exact; set => Set(ref _exact, value); }

    [Setting("Focus", SettingOrigin.User, "A sphere, as {\"Center\":{\"X\":0,\"Y\":0,\"Z\":0},\"Radius\":10}, that the single shadow map is fitted to in place of the actors' bounds; empty fits to the actors.")]
    public ShadowFocus? Focus { get => _focus; set => Set(ref _focus, value); }

    [Setting("Cascades", SettingOrigin.User, "The regions of the shadow cascades, nearest first, as a list of spheres like Focus; a host that draws a large world gives its own, kept between frames, and empty uses the single map. Moving them every frame counts as a change every frame.")]
    public IReadOnlyList<ShadowFocus>? Cascades { get => _cascades; set => SetList(ref _cascades, value); }

    [Setting("Slice ends", SettingOrigin.User, "The view depths in metres at which the first cascades end, comma separated: each of those is fitted to the slice of the view from the one before to its end and drawn afresh every frame, and the cascades after them are the Cascades' own regions.")]
    public IReadOnlyList<float>? SliceEnds { get => _sliceEnds; set => SetList(ref _sliceEnds, value); }
}
