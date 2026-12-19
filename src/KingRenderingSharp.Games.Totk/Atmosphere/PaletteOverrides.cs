using System.Collections;
using System.Numerics;

namespace KingRenderingSharp.Games.Totk.Atmosphere;

/// <summary>Palette fields the user replaces, by the game's own key names, laid over the palette and the shot.</summary>
/// <remarks>A key may reach into a nested map with dots, as <c>Cloud1.ColorHilight</c> does.</remarks>
public sealed class PaletteOverrides : IEnumerable<KeyValuePair<string, object?>>
{
    readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);
    readonly Action _changed;

    internal PaletteOverrides(Action changed) => _changed = changed;

    public int Count => _values.Count;

    /// <summary>The overrides as the palette takes them: a number, or a colour as four numbers.</summary>
    internal IReadOnlyDictionary<string, object?> Values => _values;

    public void SetFloat(string key, float value) => Put(key, value);

    public void SetColor(string key, Vector4 value) => Put(key, new object?[] { value.X, value.Y, value.Z, value.W });

    /// <summary>Takes a value as the palette's own data holds it: a number, or an array of numbers for a colour.</summary>
    internal void Put(string key, object? value)
    {
        _values[key] = value;
        _changed();
    }

    public void Remove(string key)
    {
        if (_values.Remove(key))
            _changed();
    }

    public void Clear()
    {
        if (_values.Count == 0)
            return;
        _values.Clear();
        _changed();
    }

    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _values.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
