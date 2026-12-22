using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp;

public sealed partial class RenderSettings
{
    static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    /// <summary>The settings a new renderer for <paramref name="game"/> starts with, for a host that shows or keeps them before it has one.</summary>
    public static RenderSettings Defaults(KingGame game) => GameRuntimes.CreateSettings(GameRuntimes.Create(game, null));

    /// <summary>Every group, the neutral ones first and then the game's own that this renderer has.</summary>
    public IEnumerable<(string Name, SettingsGroup Group)> AllGroups =>
        Groups.Concat(Totk is null ? [] : [(nameof(Totk), (SettingsGroup)Totk)]).Concat(Botw is null ? [] : [(nameof(Botw), (SettingsGroup)Botw)]);

    /// <summary>Every setting of every group, with what a panel needs to show it.</summary>
    public IReadOnlyList<SettingDescription> Describe() =>
    [
        .. from owner in AllGroups
           from property in owner.Group.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
           let info = property.GetCustomAttribute<SettingAttribute>()
           where info is not null
           select new SettingDescription(owner.Name, property, owner.Group, info),
    ];

    /// <summary>Sets one setting by its path, such as <c>Shadows.Resolution</c>, from text: a number, true or false, a name, or vector parts separated by commas.</summary>
    /// <returns>False when no setting has that path.</returns>
    public bool Set(string path, string text)
    {
        if (Describe().FirstOrDefault(s => string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase)) is { } setting)
        {
            setting.Property.SetValue(setting.Owner, Parse(setting.ValueType, text));
            return true;
        }

        // Palette overrides are open-ended: Totk.PaletteOverrides.Cloud1.ColorHilight=1,0,0,1 sets a number or a colour.
        const string overrides = "Totk.PaletteOverrides.";
        if (Totk is null || !path.StartsWith(overrides, StringComparison.OrdinalIgnoreCase))
            return false;
        float[] numbers = [.. text.Split(',').Select(p => float.Parse(p, CultureInfo.InvariantCulture))];
        Totk.PaletteOverrides.Put(path[overrides.Length..], numbers.Length == 1 ? numbers[0] : numbers.Cast<object?>().ToArray());
        return true;
    }

    static object? Parse(Type type, string text)
    {
        var target = Nullable.GetUnderlyingType(type) ?? type;
        if (target == typeof(string))
            return text;
        if (Nullable.GetUnderlyingType(type) is not null && text.Length == 0)
            return null;
        if (target == typeof(bool))
            return text is not ("0" or "false" or "False" or "off");
        if (target.IsEnum)
            return Enum.Parse(target, text, ignoreCase: true);
        if (target.IsGenericType && target.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
            return ParseList(target.GetGenericArguments()[0], text);
        if (target == typeof(Vector2))
            return Vector(text, 2) is [var x, var y] ? new Vector2(x, y) : throw new FormatException(text);
        if (target == typeof(Vector3))
            return Vector(text, 3) is [var x, var y, var z] ? new Vector3(x, y, z) : throw new FormatException(text);
        if (target.IsValueType && !target.IsPrimitive)
            return JsonSerializer.Deserialize(text, target, JsonOptions);
        return Convert.ChangeType(text, target, CultureInfo.InvariantCulture);
    }

    // A list is a JSON array, or for numbers their comma-separated text; empty text is no list.
    static object? ParseList(Type element, string text)
    {
        if (text.Trim().Length == 0)
            return null;
        string json = text.TrimStart().StartsWith('[') ? text : "[" + text + "]";
        return JsonSerializer.Deserialize(json, element.MakeArrayType(), JsonOptions);
    }

    static float[] Vector(string text, int count) =>
        text.Split(',').Length == count ? [.. text.Split(',').Select(p => float.Parse(p, CultureInfo.InvariantCulture))] : throw new FormatException(text);

    /// <summary>The settings as JSON: an object of groups, each an object of settings by name.</summary>
    public string ToJson()
    {
        var root = new JsonObject();
        foreach (var (name, group) in AllGroups)
        {
            var node = new JsonObject();
            foreach (var setting in Describe().Where(s => s.Group == name))
                node[setting.Name] = JsonSerializer.SerializeToNode(setting.Value, setting.ValueType, JsonOptions);
            if (ReferenceEquals(group, Totk))
                node[nameof(Totk.PaletteOverrides)] = new JsonObject(Totk.PaletteOverrides.Select(o => KeyValuePair.Create(o.Key, JsonSerializer.SerializeToNode(o.Value, JsonOptions))));
            root[name] = node;
        }

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Takes the values a <see cref="ToJson"/> text holds; a group or setting this renderer does not have is ignored, and one the text lacks keeps its value.</summary>
    public void LoadJson(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject root)
            return;
        var all = Describe();
        foreach (var (name, group) in AllGroups)
        {
            if (root[name] is not JsonObject node)
                continue;
            foreach (var setting in all.Where(s => s.Group == name && node.ContainsKey(s.Name)))
                setting.Property.SetValue(setting.Owner, node[setting.Name].Deserialize(setting.ValueType, JsonOptions));
            if (ReferenceEquals(group, Totk) && node[nameof(Totk.PaletteOverrides)] is JsonObject entries)
            {
                Totk.PaletteOverrides.Clear();
                foreach (var (key, value) in entries)
                    Totk.PaletteOverrides.Put(key, value is JsonArray array ? array.Select(v => (object?)v!.GetValue<float>()).ToArray() : value?.GetValue<float>());
            }
        }
    }

    /// <summary>Takes every value of another settings object, for putting two looks side by side.</summary>
    public void CopyFrom(RenderSettings other)
    {
        foreach (var setting in other.Describe())
            if (Describe().FirstOrDefault(s => s.Path == setting.Path) is { } mine)
                mine.Property.SetValue(mine.Owner, setting.Value);
        if (Totk is not null && other.Totk is not null)
        {
            Totk.PaletteOverrides.Clear();
            foreach (var (key, value) in other.Totk.PaletteOverrides)
                Totk.PaletteOverrides.Put(key, value);
        }
    }

    readonly Dictionary<string, int> _seen = [];

    /// <summary>The groups whose version differs from the last call's, and remembers the versions now.</summary>
    internal SettingsChange TakeChanges()
    {
        var changed = new List<string>();
        foreach (var (name, group) in AllGroups)
            if (!_seen.TryGetValue(name, out int version) || version != group.Version)
            {
                changed.Add(name);
                _seen[name] = group.Version;
            }

        return new SettingsChange(changed);
    }
}
