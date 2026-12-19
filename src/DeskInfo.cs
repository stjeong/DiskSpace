using System.Diagnostics;

namespace DiskSpace;

/// <summary>Tells DeskInfo (when it is in the Start Menu) that this process started and exited.</summary>
internal static class DeskInfo
{
    private static bool registered;

    /// <summary>Runs "DeskInfo.exe --add-program DiskSpace [pid]" when DeskInfo is in the Start Menu.</summary>
    public static void AddProgram()
    {
        if (!StartMenu.Contains("DeskInfo")) return;
        registered = Run("--add-program", "DiskSpace", Environment.ProcessId.ToString());
    }

    /// <summary>Runs "DeskInfo.exe --del-program [pid]" when <see cref="AddProgram"/> registered this process.</summary>
    public static void DeleteProgram()
    {
        if (!registered) return;
        registered = false;
        Run("--del-program", Environment.ProcessId.ToString());
    }

    /// <summary>Starts DeskInfo.exe without waiting for it; false when it cannot be started.</summary>
    private static bool Run(params string[] args)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("DeskInfo.exe", args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Debug.WriteLine(ex); // DeskInfo.exe is not on PATH: nothing to tell.
            return false;
        }
    }
}
