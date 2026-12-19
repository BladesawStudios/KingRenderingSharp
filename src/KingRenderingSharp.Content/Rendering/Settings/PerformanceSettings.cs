namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>What a frame or a load trades for speed or memory.</summary>
public sealed class PerformanceSettings : SettingsGroup
{
    int _textureMaxSize;
    bool _compactVertices, _mergedDraws;
    float _cloudResolutionScale = 0.5f;

    [Setting("Texture max size", SettingOrigin.Performance, "The largest a model's texture may be on its longest side, the levels above it left out of the card; 0 keeps them whole. Applies to models loaded after it is set.", Min = 0, Max = 8192)]
    public int TextureMaxSize { get => _textureMaxSize; set => Set(ref _textureMaxSize, value); }

    [Setting("Compact model vertices", SettingOrigin.Performance, "Stores vertices in packed form, smaller on the card. Applies to models loaded after it is set.")]
    public bool CompactModelVertices { get => _compactVertices; set => Set(ref _compactVertices, value); }

    [Setting("Merged draws", SettingOrigin.Performance, "Draws shapes that share a material as one command.")]
    public bool MergedDraws { get => _mergedDraws; set => Set(ref _mergedDraws, value); }

    [Setting("Cloud resolution scale", SettingOrigin.Performance, "The share of the frame's size the clouds are drawn at.", Min = 0.1, Max = 1)]
    public float CloudResolutionScale { get => _cloudResolutionScale; set => Set(ref _cloudResolutionScale, value); }
}
