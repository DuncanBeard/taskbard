using Microsoft.Win32;

namespace TaskBard;

/// <summary>
/// Shows the TaskBard brand mark in the tray. Picks the light, dark or High
/// Contrast variant embedded from <c>assets/tray</c> and the frame that fits
/// the primary display's DPI, and follows theme changes while running.
/// </summary>
internal sealed class TrayIconRenderer : IDisposable
{
    private readonly record struct Look(string Resource, int Size);

    private readonly NotifyIcon _target;
    private Look? _installed;
    private Icon? _icon;

    public TrayIconRenderer(NotifyIcon target)
    {
        _target = target;
        Refresh();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>Installs the variant and size that match the current theme and DPI. A no-op when they're already installed.</summary>
    public void Refresh()
    {
        var wanted = new Look(CurrentResource(), 16 * GetSystemDpi() / 96);
        if (wanted == _installed)
            return;

        var old = _icon;
        _icon = Load(wanted);
        _target.Icon = _icon;
        _installed = wanted;
        old?.Dispose();
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _icon?.Dispose();
        _icon = null;
        _installed = null;
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e) => Refresh();

    private static string CurrentResource()
    {
        if (SystemInformation.HighContrast)
            return "TaskBard.tray-hc.ico";
        return IsSystemDarkTheme() ? "TaskBard.tray-dark.ico" : "TaskBard.tray-light.ico";
    }

    private static Icon Load(Look look)
    {
        using var stream = typeof(TrayIconRenderer).Assembly.GetManifestResourceStream(look.Resource)
            ?? throw new InvalidOperationException($"Embedded tray icon {look.Resource} is missing.");
        return new Icon(stream, look.Size, look.Size);
    }

    /// <summary>
    /// Reads HKCU\...\Themes\Personalize\SystemUsesLightTheme.
    /// 0 = dark, 1 = light. Defaults to dark when the registry probe fails.
    /// </summary>
    private static bool IsSystemDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            var value = key?.GetValue("SystemUsesLightTheme");
            if (value is int intVal)
                return intVal == 0;
        }
        catch { }
        return true;
    }

    private static int GetSystemDpi()
    {
        try
        {
            var hMonitor = NativeMethods.MonitorFromPoint(0, NativeMethods.MONITOR_DEFAULTTOPRIMARY);
            if (hMonitor != nint.Zero &&
                NativeMethods.GetDpiForMonitor(hMonitor, NativeMethods.MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0 &&
                dpiX > 0)
            {
                return (int)dpiX;
            }
        }
        catch { }
        return 96;
    }
}
