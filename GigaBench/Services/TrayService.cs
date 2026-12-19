using System.Windows;
using WinForms = System.Windows.Forms;

namespace GigaBench.Services;

/// <summary>
/// The GIGA Bench icon next to the clock: shows Windows notifications (e.g. a new version) and keeps the tool
/// reachable while it is minimized during games (it must stay open for the in-game text).
/// </summary>
public static class TrayService
{
    private static WinForms.NotifyIcon? _icon;

    /// <summary>Raised when the user clicks the notification or the icon.</summary>
    public static event Action? Opened;

    public static void Start()
    {
        if (_icon != null) return;
        System.Drawing.Icon? appIcon = null;
        try
        {
            var stream = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico"))?.Stream;
            if (stream != null) appIcon = new System.Drawing.Icon(stream);
        }
        catch { }

        _icon = new WinForms.NotifyIcon
        {
            Icon = appIcon ?? System.Drawing.SystemIcons.Application,
            Text = "GIGA Bench",
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => Opened?.Invoke();
        _icon.BalloonTipClicked += (_, _) => Opened?.Invoke();
    }

    public static void Notify(string title, string text)
    {
        if (_icon == null) return;
        Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            try { _icon.ShowBalloonTip(8000, title, text, WinForms.ToolTipIcon.Info); } catch { }
        }));
    }

    public static void Stop()
    {
        if (_icon == null) return;
        _icon.Visible = false;
        _icon.Dispose();
        _icon = null;
    }
}
