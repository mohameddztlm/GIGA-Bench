using System.Windows;
using GigaBench.Models;
using GigaBench.Services;

namespace GigaBench;

/// <summary>Shows the whole report before anything leaves the PC, then opens GitHub with it.</summary>
public partial class ReportWindow : Window
{
    private readonly ReportService.Report _report;

    public ReportWindow(string context, Exception? error = null, GameInfo? game = null)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.ApplyDark(this);
        _report = ReportService.Create(context, error, game);
        ReportText.Text = _report.Text;
    }

    /// <summary>Opens the report window from anywhere (used by error messages).</summary>
    public static void Open(string context, Exception? error = null, GameInfo? game = null)
    {
        try
        {
            var w = new ReportWindow(context, error, game) { Owner = Application.Current?.MainWindow };
            w.ShowDialog();
        }
        catch (Exception ex)
        {
            StatusService.Instance.Error(Loc.Instance.Format("Status_Error", ex.Message));
        }
    }

    private void Send_Click(object sender, RoutedEventArgs e)
    {
        ReportService.OpenIssue(_report, UserText.Text);
        StatusService.Instance.Info(Loc.Instance["Rep_Opened"]);
        DialogResult = true;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText((UserText.Text.Trim() == "" ? "" : UserText.Text.Trim() + "\n\n") + _report.Text);
            StatusService.Instance.Success(Loc.Instance["Rep_Copied"]);
        }
        catch { }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
