using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Navigation;
using GigaBench.Services;

namespace GigaBench.Pages;

public partial class AboutPage : UserControl
{
    public AboutPage()
    {
        InitializeComponent();
        UpdateVersion();
        Loc.Instance.PropertyChanged += OnLocChanged;
    }

    private void OnLocChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Loc.Language)) UpdateVersion();
    }

    private void UpdateVersion() => VersionText.Text = Loc.Instance.Format("About_Version", App.Version);

    private void Report_Click(object sender, System.Windows.RoutedEventArgs e) => ReportWindow.Open("Problem report");

    private void Repo_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo($"https://github.com/{UpdateService.GigaRepo}") { UseShellExecute = true }); }
        catch { }
    }

    private void Link_Navigate(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) { StatusService.Instance.Error(Loc.Instance.Format("Status_Error", ex.Message)); }
        e.Handled = true;
    }
}
