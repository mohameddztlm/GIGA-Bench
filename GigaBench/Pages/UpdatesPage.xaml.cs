using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GigaBench.Services;

namespace GigaBench.Pages;

public partial class UpdatesPage : UserControl
{
    private bool _working;

    public UpdatesPage()
    {
        InitializeComponent();
        UpdateService.Instance.PropertyChanged += (_, _) => Refresh();
        HelixManager.Instance.PropertyChanged += (_, _) => Refresh();
        Loc.Instance.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Loc.Language)) Refresh(); };
        Loaded += (_, _) => Refresh();
    }

    private void Refresh()
    {
        var u = UpdateService.Instance;
        var h = HelixManager.Instance;
        var loc = Loc.Instance;
        bool busy = u.IsChecking || _working || h.IsBusy || h.IsSetupRunning;

        var last = u.LastCheck != default ? u.LastCheck : SettingsService.Instance.Current.LastUpdateCheck;
        LastCheckText.Text = last == default ? loc["Upd_NeverChecked"] : loc.Format("Upd_LastCheck", last.ToString("yyyy-MM-dd HH:mm"));
        CheckButton.IsEnabled = !busy;

        // GIGA Bench
        if (u.GigaUpdate)
        {
            GigaState.Text = loc.Format("Upd_NewVersion", App.Version, u.GigaLatest);
            GigaState.Foreground = Brush("#FFB020");
        }
        else
        {
            GigaState.Text = u.GigaLatest == "" ? loc.Format("Upd_GigaNoRelease", App.Version) : loc.Format("Upd_UpToDate", App.Version);
            GigaState.Foreground = Brush("#3DDC84");
        }
        GigaButton.Visibility = u.GigaUpdate ? Visibility.Visible : Visibility.Collapsed;
        GigaButton.IsEnabled = !busy;
        GigaNotes.Text = u.GigaNotes;
        GigaNotes.Visibility = u.GigaUpdate && u.GigaNotes != "" ? Visibility.Visible : Visibility.Collapsed;

        // HelixSR
        var current = h.Version == "" ? loc["Upd_NotDownloaded"] : h.Version;
        if (u.HelixUpdate)
        {
            HelixState.Text = loc.Format("Upd_NewVersion", current, u.HelixLatest);
            HelixState.Foreground = Brush("#FFB020");
        }
        else
        {
            HelixState.Text = loc.Format("Upd_UpToDate", current);
            HelixState.Foreground = Brush("#3DDC84");
        }
        HelixButton.Visibility = u.HelixUpdate ? Visibility.Visible : Visibility.Collapsed;
        HelixButton.IsEnabled = !busy;
        HelixNotes.Text = u.HelixNotes;
        HelixNotes.Visibility = u.HelixUpdate && u.HelixNotes != "" ? Visibility.Visible : Visibility.Collapsed;

        // Games
        var games = u.OutdatedGames;
        GamesCard.Visibility = games.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        GamesList.Text = string.Join("\n", games.Select(g =>
        {
            var v = Services.HelixInstaller.InstalledVersion(g);
            return "•  " + g.Name + "   (" + (v == "" ? "?" : v) + " → " + h.Version + ")";
        }));
        GamesButton.IsEnabled = !busy;
    }

    private static SolidColorBrush Brush(string c) => new((Color)ColorConverter.ConvertFromString(c));

    private async void Check_Click(object sender, RoutedEventArgs e) => await UpdateService.Instance.CheckAsync(notify: false);

    private async void UpdateGiga_Click(object sender, RoutedEventArgs e)
    {
        _working = true;
        Refresh();
        try { await UpdateService.Instance.UpdateGigaAsync(); }
        finally { _working = false; Refresh(); }
    }

    private async void UpdateHelix_Click(object sender, RoutedEventArgs e)
    {
        _working = true;
        Refresh();
        try
        {
            // Download the new release; the HelixSR card in the library then asks for the build choices and consent
            if (await HelixManager.Instance.DownloadLatestAsync() && !HelixManager.Instance.IsBuilt)
            {
                StatusService.Instance.Warning(Loc.Instance["Upd_HelixBuildNext"]);
                if (Window.GetWindow(this) is MainWindow main) main.ShowLibrary();
            }
        }
        finally { _working = false; UpdateService.Instance.Raise(); Refresh(); }
    }

    private async void UpdateGames_Click(object sender, RoutedEventArgs e)
    {
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        _working = true;
        Refresh();
        status.SetBusy(true);
        try
        {
            foreach (var g in UpdateService.Instance.OutdatedGames)
            {
                if (HelixInstaller.IsGameRunning(g))
                {
                    status.Warning(loc.Format("Upd_GameRunning", g.Name));
                    continue;
                }
                try
                {
                    await Task.Run(() => HelixInstaller.Update(g));
                    status.Success(loc.Format("Upd_GameUpdated", g.Name, HelixManager.Instance.Version));
                }
                catch (Exception ex)
                {
                    status.Error(loc.Format("Install_Failed", ex.Message));
                }
            }
        }
        finally
        {
            status.SetBusy(false);
            _working = false;
            UpdateService.Instance.Raise();
            Refresh();
        }
    }
}
