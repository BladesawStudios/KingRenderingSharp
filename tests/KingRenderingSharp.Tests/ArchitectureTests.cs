namespace KingRenderingSharp.Tests;

// What is specific to one game stays behind IGameRuntime: only the runtime factory, the per-game feature classes and the settings that hold each game's own group may name a game's types.
public class ArchitectureTests
{
    static readonly string[] Allowed = ["GameRuntimes.cs", "RenderSettings.cs", "RenderSettings.Access.cs", Path.Combine("Features", "TotkFeatures.cs"), Path.Combine("Features", "BotwFeatures.cs")];

    [Fact]
    public void OnlyTheRuntimeFactoryAndFeaturesNameAGamesTypes()
    {
        string facade = Path.GetFullPath(Path.Combine(SourceDirectory(), "..", "..", "src", "KingRenderingSharp"));
        var offenders = Directory.EnumerateFiles(facade, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => !Allowed.Any(a => f.EndsWith(a, StringComparison.Ordinal)))
            .Where(f => File.ReadAllText(f).Contains("KingRenderingSharp.Games.", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(facade, f))
            .Order()
            .ToArray();
        Assert.Empty(offenders);
    }

    static string SourceDirectory([System.Runtime.CompilerServices.CallerFilePath] string callerFile = "") => Path.GetDirectoryName(callerFile)!;
}
