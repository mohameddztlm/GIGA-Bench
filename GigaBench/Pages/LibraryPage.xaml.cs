using System.Windows;
using System.Windows.Controls;
using GigaBench.Services;

namespace GigaBench.Pages;

public partial class LibraryPage : UserControl
{
    public LibraryPage() => InitializeComponent();

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        var status = StatusService.Instance;
        ScanButton.IsEnabled = false;
        status.SetBusy(true);
        try
        {
            status.Info(Loc.Instance["Status_Scan_Start"]);
            await Task.Delay(1200);   // real scanning arrives in stage 2
            status.Warning(Loc.Instance["Status_Scan_Soon"]);
        }
        finally
        {
            status.SetBusy(false);
            ScanButton.IsEnabled = true;
        }
    }

    private void AddManual_Click(object sender, RoutedEventArgs e) =>
        StatusService.Instance.Warning(Loc.Instance["Status_Manual_Soon"]);
}
