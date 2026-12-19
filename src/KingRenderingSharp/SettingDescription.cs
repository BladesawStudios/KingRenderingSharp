using System.Reflection;
using KingRenderingSharp.Content.Rendering.Settings;

namespace KingRenderingSharp;

/// <summary>One setting as a settings panel or a command line sees it.</summary>
public sealed class SettingDescription
{
    internal SettingDescription(string group, PropertyInfo property, SettingsGroup owner, SettingAttribute info)
    {
        Group = group;
        Property = property;
        Owner = owner;
        Info = info;
    }

    /// <summary>The group's name in <see cref="RenderSettings"/>, such as Shadows or Totk.</summary>
    public string Group { get; }

    /// <summary>The setting's name within its group.</summary>
    public string Name => Property.Name;

    /// <summary>The group and name joined by a dot, which is how <see cref="RenderSettings.Set"/> and presets name it.</summary>
    public string Path => $"{Group}.{Name}";

    public string Label => Info.Label;
    public SettingOrigin Origin => Info.Origin;
    public string Description => Info.Description;
    public double Min => Info.Min;
    public double Max => Info.Max;
    public Type ValueType => Property.PropertyType;

    internal PropertyInfo Property { get; }
    internal SettingsGroup Owner { get; }
    SettingAttribute Info { get; }

    public object? Value => Property.GetValue(Owner);
}
