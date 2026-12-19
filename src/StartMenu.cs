namespace DiskSpace;

/// <summary>Looks up programs registered in the Start Menu.</summary>
internal static class StartMenu
{
    /// <summary>True when a "<paramref name="name"/>.lnk" shortcut exists in the user or common Start Menu.</summary>
    public static bool Contains(string name)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var folder in (Environment.SpecialFolder[])
                 [Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu])
        {
            try
            {
                string dir = Environment.GetFolderPath(folder);
                if (dir.Length > 0 && Directory.Exists(dir) &&
                    Directory.EnumerateFiles(dir, name + ".lnk", options).Any())
                    return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Treat an unreadable Start Menu as "not registered".
            }
        }
        return false;
    }
}
