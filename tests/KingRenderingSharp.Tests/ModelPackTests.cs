using BfShaderSharp.Pack;
using KingRenderingSharp.Content.Packs;

namespace KingRenderingSharp.Tests;

/// <summary>Which model entries of a pack a name asks for.</summary>
public sealed class ModelPackTests : IDisposable
{
    readonly string _path = Path.Combine(Path.GetTempPath(), "models-" + Guid.NewGuid().ToString("N") + ".bfap");

    IReadOnlyList<string> Find(string name, params string[] entries)
    {
        using (FileStream output = File.Create(_path))
        {
            PackWriter writer = new(output);
            foreach (string entry in entries) writer.AddEntry(PackEntryKind.Model, entry, writer.Add([1]));
            writer.Finish();
        }

        using AssetPack pack = AssetPack.Open(_path);
        return ModelPack.FindModels(pack, name);
    }

    [Fact]
    public void AFileStemAsksForEveryModelOfTheFile() =>
        Assert.Equal(["Bass-1A/Bass", "Bass-1A/Bass_Boneless"], Find("Bass-1A", "Bass-1A/Bass_Boneless", "Bass-1A/Bass", "Other"));

    [Fact]
    public void AFileOfOneModelGivesThatOne() => Assert.Equal(["Bear"], Find("Bear", "Bear", "Bear_Far"));

    [Fact]
    public void AStemAndAModelNameAsksForThatModel() =>
        Assert.Equal(["Bass/Bass_Boneless"], Find("Bass.Bass_Boneless", "Bass/Bass", "Bass/Bass_Boneless"));

    [Fact]
    public void ANameNoEntryMatchesAsksForTheFirst() => Assert.Equal(["Bass"], Find("Trout", "Bass"));

    [Fact]
    public void APackWithoutModelsGivesNone() => Assert.Empty(Find("Bass"));

    [Theory]
    [InlineData("Bass-1A/Bass_Boneless", "Bass_Boneless")]
    [InlineData("Bear", "Bear")]
    public void AModelGoesByItsNameInItsFile(string entry, string name) => Assert.Equal(name, ModelPack.NameOf(entry));

    public void Dispose() => File.Delete(_path);
}
