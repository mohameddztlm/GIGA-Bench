using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using GigaBench.Pages;
using GigaBench.Services;

namespace GigaBench;

public partial class MainWindow : Window
{
    private readonly LibraryPage _library = new();
    private readonly SettingsPage _settings = new();
    private readonly AboutPage _about = new();

    public MainWindow()
    {
        InitializeComponent();
        StatusService.Instance.Entries.CollectionChanged += (_, _) => ScrollLogToEnd();
        NavLibrary.IsChecked = true;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton rb || PageHost == null) return;
        PageHost.Content = (rb.Tag as string) switch
        {
            "settings" => _settings,
            "about" => _about,
            _ => _library,
        };
    }

    /// <summary>Opens a game's page in the main area.</summary>
    public void ShowGame(Models.GameInfo game)
    {
        PageHost.Content = new GamePage(game);
    }

    /// <summary>Back to the game library.</summary>
    public void ShowLibrary()
    {
        if (NavLibrary.IsChecked == true) PageHost.Content = _library;
        else NavLibrary.IsChecked = true;
    }

    private void LangSwitch_Click(object sender, RoutedEventArgs e) =>
        App.SetLanguage(Loc.Instance.Language == "ar" ? "en" : "ar");

    private void LogToggle_Click(object sender, RoutedEventArgs e)
    {
        LogPanel.Visibility = LogPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        ScrollLogToEnd();
    }

    private void LogOpenFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(StatusService.Instance.LogFolder);

    private void LogClear_Click(object sender, RoutedEventArgs e) => StatusService.Instance.Entries.Clear();

    private void ScrollLogToEnd() =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => LogScroll.ScrollToEnd()));

    public static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusService.Instance.Error(Loc.Instance.Format("Status_Error", ex.Message));
        }
    }

    // Dark title bar on Windows 10/11
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));        // dark mode
            int caption = 0x00181212;                                     // 18,18,24 as 0x00BBGGRR
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));   // caption color (Windows 11)
        }
        catch { }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
