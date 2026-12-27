namespace DiskSpace;

/// <summary>Looks up programs registered in the Start Menu.</summary>
internal static class StartMenu
{
    /// <summary>
    /// The executable a "<paramref name="name"/>.lnk" shortcut in the user or common Start Menu points to;
    /// null when there is no such shortcut or its target file cannot be found.
    /// </summary>
    public static string? FindProgram(string name)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var folder in (Environment.SpecialFolder[])
                 [Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu])
        {
            try
            {
                string dir = Environment.GetFolderPath(folder);
                if (dir.Length == 0 || !Directory.Exists(dir)) continue;
                foreach (string shortcut in Directory.EnumerateFiles(dir, name + ".lnk", options))
                {
                    string? target = ResolveShortcut(shortcut);
                    if (target is not null && File.Exists(target)) return target;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Treat an unreadable Start Menu as "not registered".
            }
        }
        return null;
    }

    /// <summary>Reads a .lnk file's target path through the Windows Script Host shell object.</summary>
    private static string? ResolveShortcut(string shortcutPath)
    {
        object? shell = null;
        try
        {
            Type? type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            shell = Activator.CreateInstance(type);
            dynamic shortcut = ((dynamic)shell!).CreateShortcut(shortcutPath);
            string? target = shortcut.TargetPath as string;
            return string.IsNullOrWhiteSpace(target) ? null : target;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or
            Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException or
            MissingMethodException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (shell is not null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }
}
