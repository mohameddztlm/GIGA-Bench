using System.IO;
using System.ComponentModel;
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
        _loading = false;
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
