using KingRenderingSharp.Core.Rom.Games;
using KingRenderingSharp.Scene;

namespace KingRenderingSharp.Tests;

// Reads the game's own files, so it runs where KRS_TOTK_ROMFS names a Tears of the Kingdom romfs and does nothing elsewhere.
public class ActorVariationsTests
{
    [Fact]
    public void AnActorThatInheritsItsModelInfoGetsTheParentsVariations()
    {
        if (Environment.GetEnvironmentVariable("KRS_TOTK_ROMFS") is not { Length: > 0 } romfs)
            return;
        using var rom = TotkRom.Open(romfs);

        var child = ActorVariations.Prepare(rom, "Armor_001_Lower", "Armor_001_Lower");
        var parent = ActorVariations.Prepare(rom, "Armor_001_Head", "Armor_001_Head");

        Assert.NotEmpty(parent.Variations);
        Assert.Equal(parent.Variations, child.Variations);
    }
}
