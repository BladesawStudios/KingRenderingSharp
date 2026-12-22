using System.Runtime.InteropServices;

namespace KingRenderingSharp.Packing;

/// <summary>Puts one file in a second place without writing its bytes again.</summary>
static class FileLink
{
    [DllImport("kernel32", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string name, string existing, IntPtr security);

    [DllImport("libc", EntryPoint = "link")]
    private static extern int Link([MarshalAs(UnmanagedType.LPUTF8Str)] string existing, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    /// <summary>Hard-links <paramref name="name"/> to <paramref name="existing"/>, or copies it where the drive cannot link.</summary>
    /// <remarks>The two names are one file, so neither may be written into afterwards; replacing or deleting either leaves the other.</remarks>
    public static void LinkOrCopy(string existing, string name)
    {
        bool linked = OperatingSystem.IsWindows() ? CreateHardLink(name, existing, IntPtr.Zero) : Link(existing, name) == 0;
        if (!linked) File.Copy(existing, name, true);
    }
}
