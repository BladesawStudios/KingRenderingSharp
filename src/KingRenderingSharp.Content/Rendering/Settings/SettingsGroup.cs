namespace KingRenderingSharp.Content.Rendering.Settings;

/// <summary>A set of related settings that counts its changes, so a renderer can tell what to redo by comparing one number.</summary>
public abstract class SettingsGroup
{
    /// <summary>Goes up by one with every change of a setting's value; setting a value it already has changes nothing.</summary>
    public int Version { get; private set; }

    /// <summary>Takes <paramref name="value"/> if it differs from the field's, and counts the change.</summary>
    protected void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        Version++;
    }

    /// <summary>Counts a change made inside a value the group holds, as an edit of a list does.</summary>
    protected internal void Touch() => Version++;
}
