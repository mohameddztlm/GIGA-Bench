using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using GigaBench.Services;

namespace GigaBench.Pages;

public partial class SettingsPage : UserControl
{
    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += (_, _) => LoadValues();
        Loc.Instance.PropertyChanged += OnLocChanged;
    }

    private void OnLocChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Loc.Language)) LoadValues();
    }

    private void LoadValues()
    {
        _loading = true;
        var s = SettingsService.Instance.Current;
        LangAr.IsChecked = Loc.Instance.Language == "ar";
        LangEn.IsChecked = Loc.Instance.Language == "en";
        ToolsFolderBox.Text = s.ToolsFolder;
        CheckUpdatesBox.IsChecked = s.CheckUpdatesOnStart;
        OverlayBox.IsChecked = s.ShowOverlay;
        foreach (var rb in PositionPanel.Children.OfType<RadioButton>())
            rb.IsChecked = (rb.Tag as string) == s.OverlayPlacement;
        UpdateRtss();
        _loading = false;
    }

    private void UpdateRtss()
    {
        var loc = Loc.Instance;
        var state = RtssOsd.GetState();
        RtssText.Text = loc["Osd_Rtss_" + state];
        RtssText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(state switch
        {
            RtssOsd.State.Running => "#3DDC84",
            RtssOsd.State.InstalledNotRunning => "#FFB020",
            _ => "#FF5A5F",
        }));
        RtssStartButton.Visibility = state == RtssOsd.State.InstalledNotRunning ? Visibility.Visible : Visibility.Collapsed;
        RtssGetButton.Visibility = state == RtssOsd.State.NotInstalled ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Overlay_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SettingsService.Instance.Current.ShowOverlay = OverlayBox.IsChecked == true;
        SettingsService.Instance.Save();
        StatusService.Instance.Success(Loc.Instance["Status_SettingsSaved"]);
    }

    private void Position_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SettingsService.Instance.Current.OverlayPlacement = (sender as FrameworkElement)?.Tag as string ?? "underosd";
        SettingsService.Instance.Save();
        StatusService.Instance.Success(Loc.Instance["Status_SettingsSaved"]);
    }

    private void RtssStart_Click(object sender, RoutedEventArgs e)
    {
        if (RtssOsd.StartRtss()) StatusService.Instance.Success(Loc.Instance["Osd_RtssStarted"]);
        Dispatcher.BeginInvoke(new Action(UpdateRtss), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void RtssGet_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("https://www.msi.com/Landing/afterburner/graphics-cards") { UseShellExecute = true }); }
        catch { }
    }

    private void Lang_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        App.SetLanguage(ReferenceEquals(sender, LangEn) ? "en" : "ar");
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var settings = SettingsService.Instance;
        var dialog = new OpenFolderDialog { Title = Loc.Instance["Settings_ToolsFolder"] };
        if (Directory.Exists(settings.Current.ToolsFolder))
            dialog.InitialDirectory = settings.Current.ToolsFolder;

        if (dialog.ShowDialog() != true) return;

        settings.Current.ToolsFolder = dialog.FolderName;
        settings.Save();
        ToolsFolderBox.Text = dialog.FolderName;
        StatusService.Instance.Success(Loc.Instance.Format("Status_FolderSet", dialog.FolderName));
    }

    private void OpenToolsFolder_Click(object sender, RoutedEventArgs e) =>
        MainWindow.OpenFolder(SettingsService.Instance.Current.ToolsFolder);

    private void CheckUpdates_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SettingsService.Instance.Current.CheckUpdatesOnStart = CheckUpdatesBox.IsChecked == true;
        SettingsService.Instance.Save();
        StatusService.Instance.Success(Loc.Instance["Status_SettingsSaved"]);
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e) =>
        MainWindow.OpenFolder(StatusService.Instance.LogFolder);
}
