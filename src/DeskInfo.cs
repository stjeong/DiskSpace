using System.Text;

namespace DiskSpace;

/// <summary>
/// Lists this process under DeskInfo's "Programs" by sending WM_COPYDATA to the DeskInfo window
/// (dwData = command, lpData = UTF-8 JSON). The window is learned from DeskInfo's theme message.
/// </summary>
internal static class DeskInfo
{
    // Same values as DeskInfo's MainForm.CMD_ADD_PROGRAM / CMD_DEL_PROGRAM.
    private const int CMD_ADD_PROGRAM = 1;
    private const int CMD_DEL_PROGRAM = 2;

    private const string ProgramName = "DiskSpace";

    private static IntPtr registeredWith;

    /// <summary>The DeskInfo window: lParam of its last theme message; zero until one arrives.</summary>
    public static IntPtr Window { get; private set; }

    /// <summary>Keeps the DeskInfo window from a theme message and registers this process with it (once per window).</summary>
    public static void SetWindow(IntPtr window)
    {
        if (window == IntPtr.Zero) return;
        Window = window;
        if (registeredWith == window) return;
        if (Send(CMD_ADD_PROGRAM, $$"""{ "name": "{{ProgramName}}", "pid": {{Environment.ProcessId}} }"""))
            registeredWith = window;
    }

    /// <summary>Removes this process from DeskInfo when <see cref="SetWindow"/> registered it.</summary>
    public static void DeleteProgram()
    {
        if (registeredWith == IntPtr.Zero) return;
        registeredWith = IntPtr.Zero;
        Send(CMD_DEL_PROGRAM, $$"""{ "pid": {{Environment.ProcessId}} }""");
    }

    /// <summary>True when DeskInfo did the command.</summary>
    private static bool Send(int command, string json) =>
        NativeMethods.SendCopyData(Window, command, Encoding.UTF8.GetBytes(json));
}
