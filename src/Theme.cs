using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace DiskSpace;

/// <summary>"기본" follows the theme DeskInfo reports; the others are fixed.</summary>
internal enum ThemeMode { Default, Light, Dark }

/// <summary>Light/dark theme: the saved choice, DeskInfo's theme, the dark colors and the dark menu/toolbar renderer.</summary>
internal static class Theme
{
    private const string KeyPath = @"Software\DiskSpace";
    private const string ModeValue = "ThemeMode";
    private const string DeskInfoValue = "DeskInfoDark";
    private const string LegacyDarkValue = "DarkTheme"; // 1.0.8: 1 = dark

    /// <summary>Registered message DeskInfo posts with its theme: wParam 1 = dark, 0 = light. 0 when unavailable.</summary>
    public static readonly uint SetCurrentThemeMessage = NativeMethods.RegisterMessage("sysnet.DeskInfo.SetCurrentTheme");

    /// <summary>Registered message that asks DeskInfo for its theme: wParam = the window to answer to.</summary>
    public static readonly uint GetCurrentThemeMessage = NativeMethods.RegisterMessage("sysnet.DeskInfo.GetCurrentTheme");

    public static readonly Color Back = Color.FromArgb(30, 30, 30);
    public static readonly Color Surface = Color.FromArgb(45, 45, 48);
    public static readonly Color Text = Color.FromArgb(232, 232, 232);
    public static readonly Color DisabledText = Color.FromArgb(128, 128, 128);
    public static readonly Color Border = Color.FromArgb(78, 78, 82);
    public static readonly Color Highlight = Color.FromArgb(66, 66, 72);
    public static readonly Color Pressed = Color.FromArgb(86, 86, 94);

    private static ThemeMode? mode;
    private static bool? deskInfoDark;

    /// <summary>The user's choice, kept in HKCU so it survives restarts and updates.</summary>
    public static ThemeMode Mode
    {
        get => mode ??= LoadMode();
        set
        {
            if (Mode == value) return;
            mode = value;
            Save(key =>
            {
                key.SetValue(ModeValue, (int)value, RegistryValueKind.DWord);
                key.DeleteValue(LegacyDarkValue, throwOnMissingValue: false);
            });
        }
    }

    /// <summary>
    /// The theme DeskInfo last reported. Saved too, so that "기본" starts with the last known theme
    /// (the start-up dialog is shown before DeskInfo can answer).
    /// </summary>
    public static bool DeskInfoDark
    {
        get => deskInfoDark ??= Load(key => key.GetValue(DeskInfoValue) is int value && value != 0);
        set
        {
            if (DeskInfoDark == value) return;
            deskInfoDark = value;
            Save(key => key.SetValue(DeskInfoValue, value ? 1 : 0, RegistryValueKind.DWord));
        }
    }

    /// <summary>The theme in effect: the user's choice, or DeskInfo's theme for <see cref="ThemeMode.Default"/>.</summary>
    public static bool IsDark => Mode switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => DeskInfoDark,
    };

    /// <summary>Makes every menu, toolbar and status bar that uses the manager renderer follow the theme.</summary>
    public static void ApplyToolStripRenderer()
    {
        if (IsDark) ToolStripManager.Renderer = new DarkRenderer();
        else ToolStripManager.RenderMode = ToolStripManagerRenderMode.Professional; // back to the default renderer
    }

    public static void ApplyTitleBar(Form form)
    {
        if (form.IsHandleCreated) NativeMethods.SetDarkTitleBar(form.Handle, IsDark);
    }

    private static ThemeMode LoadMode() => Load(key =>
    {
        if (key.GetValue(ModeValue) is int value && Enum.IsDefined((ThemeMode)value)) return (ThemeMode)value;
        return key.GetValue(LegacyDarkValue) is int legacy && legacy != 0 ? ThemeMode.Dark : ThemeMode.Default;
    });

    private static T? Load<T>(Func<RegistryKey, T> read)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath);
            return key is null ? default : read(key);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return default;
        }
    }

    private static void Save(Action<RegistryKey> write)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
            write(key);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // The theme still applies to this run; it just won't be remembered.
        }
    }

    private sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) => RoundedEdges = false;

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            // Items with their own color (e.g. the red error button) keep it.
            if (!e.Item.Enabled) e.TextColor = DisabledText;
            else if (e.Item.ForeColor == SystemColors.ControlText) e.TextColor = Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item is { Enabled: false } ? DisabledText : Text;
            base.OnRenderArrow(e);
        }

        /// <summary>The stock check mark is a black glyph: draw a light one, sized from the item (so DPI-scaled).</summary>
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            Graphics g = e.Graphics;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(e.Item.Enabled ? Text : DisabledText, Math.Max(1.5f, r.Width / 9f));
            g.DrawLines(pen,
            [
                new PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.72f),
                new PointF(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.28f),
            ]);
            g.SmoothingMode = old;
        }
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => Surface;
        public override Color MenuStripGradientEnd => Surface;
        public override Color ToolStripGradientBegin => Surface;
        public override Color ToolStripGradientMiddle => Surface;
        public override Color ToolStripGradientEnd => Surface;
        public override Color ToolStripPanelGradientBegin => Surface;
        public override Color ToolStripPanelGradientEnd => Surface;
        public override Color ToolStripContentPanelGradientBegin => Surface;
        public override Color ToolStripContentPanelGradientEnd => Surface;
        public override Color StatusStripGradientBegin => Surface;
        public override Color StatusStripGradientEnd => Surface;
        public override Color ToolStripBorder => Border;
        public override Color ToolStripDropDownBackground => Surface;
        public override Color ImageMarginGradientBegin => Surface;
        public override Color ImageMarginGradientMiddle => Surface;
        public override Color ImageMarginGradientEnd => Surface;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Border;
        public override Color MenuItemSelected => Highlight;
        public override Color MenuItemSelectedGradientBegin => Highlight;
        public override Color MenuItemSelectedGradientEnd => Highlight;
        public override Color MenuItemPressedGradientBegin => Surface;
        public override Color MenuItemPressedGradientMiddle => Surface;
        public override Color MenuItemPressedGradientEnd => Surface;
        public override Color ButtonSelectedHighlight => Highlight;
        public override Color ButtonSelectedHighlightBorder => Border;
        public override Color ButtonSelectedBorder => Border;
        public override Color ButtonSelectedGradientBegin => Highlight;
        public override Color ButtonSelectedGradientMiddle => Highlight;
        public override Color ButtonSelectedGradientEnd => Highlight;
        public override Color ButtonPressedHighlight => Pressed;
        public override Color ButtonPressedHighlightBorder => Border;
        public override Color ButtonPressedBorder => Border;
        public override Color ButtonPressedGradientBegin => Pressed;
        public override Color ButtonPressedGradientMiddle => Pressed;
        public override Color ButtonPressedGradientEnd => Pressed;
        public override Color ButtonCheckedHighlight => Pressed;
        public override Color ButtonCheckedHighlightBorder => Border;
        public override Color ButtonCheckedGradientBegin => Pressed;
        public override Color ButtonCheckedGradientMiddle => Pressed;
        public override Color ButtonCheckedGradientEnd => Pressed;
        public override Color CheckBackground => Surface;
        public override Color CheckSelectedBackground => Highlight;
        public override Color CheckPressedBackground => Pressed;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Surface;
        public override Color GripDark => Border;
        public override Color GripLight => Surface;
        public override Color OverflowButtonGradientBegin => Surface;
        public override Color OverflowButtonGradientMiddle => Surface;
        public override Color OverflowButtonGradientEnd => Surface;
    }
}
