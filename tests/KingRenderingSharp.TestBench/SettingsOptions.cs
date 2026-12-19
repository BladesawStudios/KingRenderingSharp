namespace KingRenderingSharp.TestBench;

/// <summary>The bench's way to change settings: a JSON preset with <c>--settings</c>, then <c>--set Group.Name=value;...</c>, each over the last.</summary>
static class SettingsOptions
{
    public const string Usage = "[--settings <preset.json>] [--set Group.Name=value;Group.Name=value] [--list-settings 1] ";

    public static void Apply(RenderSettings settings, IReadOnlyDictionary<string, string> options)
    {
        if (options.TryGetValue("settings", out var file))
            settings.LoadJson(File.ReadAllText(file));
        if (options.TryGetValue("set", out var set))
            foreach (string entry in set.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                int at = entry.IndexOf('=');
                if (at < 0 || !settings.Set(entry[..at].Trim(), entry[(at + 1)..].Trim()))
                    throw new ArgumentException($"No setting for '{entry}'. Run with --list-settings 1 to see them.");
            }

        if (options.ContainsKey("list-settings"))
            foreach (var setting in settings.Describe())
                Console.WriteLine($"{setting.Path} = {setting.Value} [{setting.Origin}] {setting.Description}");
    }
}
