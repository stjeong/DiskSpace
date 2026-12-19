namespace DiskSpace;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Updater.CleanupAfterUpdate(); // removes the previous exe left by a self-update

        try
        {
            Run(args);
        }
        finally
        {
            DeskInfo.DeleteProgram(); // registered when DeskInfo answered the main window's theme request
        }
    }

    private static void Run(string[] args)
    {
        string? path = args.Length > 0 ? args[0] : null;
        if (string.IsNullOrWhiteSpace(path))
        {
            using var dlg = new DriveSelectForm();
            if (dlg.ShowDialog() != DialogResult.OK)
                return;
            if (!dlg.Skipped && dlg.SelectedPath is null)
                return;
            path = dlg.Skipped ? null : dlg.SelectedPath; // skipped: open the main window with no scan
        }

        Application.Run(new MainForm(path));
    }
}
