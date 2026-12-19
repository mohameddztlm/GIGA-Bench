using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using GigaBench.Models;
using GigaBench.Services;

namespace GigaBench.Pages;

public partial class LibraryPage : UserControl
{
    private readonly ICollectionView? _view;
    private string _platform = "All";
    private string _drive = "";
    private bool _firstLoad = true;

    public LibraryPage()
    {
        InitializeComponent();

        var games = GameLibrary.Instance.Games;
        _view = CollectionViewSource.GetDefaultView(games);
        _view.Filter = Matches;
        _view.SortDescriptions.Add(new SortDescription(nameof(GameInfo.Name), ListSortDirection.Ascending));
        GamesList.ItemsSource = _view;

        games.CollectionChanged += (_, _) => { RebuildDrives(); UpdateState(); };
        Loc.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Loc.Language)) UpdateState();
        };
        Loaded += OnLoaded;
        HelixManager.Instance.PropertyChanged += (_, _) => UpdateHelixBanner();
        Loc.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Loc.Language)) UpdateHelixBanner();
        };
        UpdateHelixBanner();

        PlatformAll.IsChecked = true;
        DriveAll.IsChecked = true;
        RebuildDrives();
        UpdateState();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_firstLoad) return;
        _firstLoad = false;
        if (GameLibrary.Instance.Games.Count == 0) await RunScan();
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await RunScan();

    private async Task RunScan()
    {
        ScanButton.IsEnabled = false;
        try { await GameLibrary.Instance.ScanAsync(); }
        finally { ScanButton.IsEnabled = true; }
    }

    private void AddManual_Click(object sender, RoutedEventArgs e)
    {
        var window = new AddGameWindow { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            // Make sure the new game is visible
            SearchBox.Text = "";
            PlatformAll.IsChecked = true;
            DriveAll.IsChecked = true;
            Refresh();
        }
    }

    private void Card_Click(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is GameInfo g)
            StatusService.Instance.Info(Loc.Instance.Format("Status_Game_Selected", g.Name));
    }

    // ---------- HelixSR banner ----------

    private void UpdateHelixBanner()
    {
        var h = HelixManager.Instance;
        var loc = Loc.Instance;
        bool busy = h.IsBusy || h.IsSetupRunning;

        if (h.IsSetupRunning)
        {
            SetHelixIcon("\uE895", "#00B4FF");
            HelixTitle.Text = loc["Helix_Building_Title"];
            HelixText.Text = loc["Helix_Steps"];
            HelixMainButton.Visibility = Visibility.Collapsed;
            HelixExistingButton.Visibility = Visibility.Collapsed;
            HelixOpenButton.Visibility = Visibility.Visible;
        }
        else if (h.Folder == "")
        {
            SetHelixIcon("\uE7BA", "#FFB020");
            HelixTitle.Text = loc["Helix_NotReady_Title"];
            HelixText.Text = loc["Helix_NotReady_Text"];
            HelixMainButton.Content = loc["Helix_Prepare"];
            HelixMainButton.Visibility = Visibility.Visible;
            HelixExistingButton.Visibility = Visibility.Visible;
            HelixOpenButton.Visibility = Visibility.Collapsed;
        }
        else if (!h.IsBuilt)
        {
            SetHelixIcon("\uE7BA", "#FFB020");
            HelixTitle.Text = loc.Format("Helix_NotBuilt_Title", h.Version);
            HelixText.Text = loc["Helix_NotBuilt_Text"];
            HelixMainButton.Content = loc["Helix_Build"];
            HelixMainButton.Visibility = Visibility.Visible;
            HelixExistingButton.Visibility = Visibility.Visible;
            HelixOpenButton.Visibility = Visibility.Visible;
        }
        else
        {
            SetHelixIcon("\uE73E", "#3DDC84");
            HelixTitle.Text = loc.Format("Helix_Ready_Title", h.Version);
            HelixText.Text = h.HasPresetK ? loc["Helix_PresetK_Yes"] : loc["Helix_PresetK_No"];
            HelixMainButton.Content = loc["Helix_Rebuild"];
            HelixMainButton.Visibility = Visibility.Visible;
            HelixExistingButton.Visibility = Visibility.Collapsed;
            HelixOpenButton.Visibility = Visibility.Visible;
        }

        HelixMainButton.IsEnabled = !busy;
        HelixExistingButton.IsEnabled = !busy;
    }

    private void SetHelixIcon(string glyph, string color)
    {
        HelixIcon.Text = glyph;
        HelixIcon.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }

    private async void HelixMain_Click(object sender, RoutedEventArgs e)
    {
        var h = HelixManager.Instance;
        if (h.Folder == "")
        {
            if (!await h.DownloadLatestAsync()) return;
            if (h.IsBuilt) return;   // an already built copy was found
        }
        await h.RunSetupAsync();
    }

    private void HelixExisting_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.Instance["Helix_PickFolder"] };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            HelixManager.Instance.UseExisting(dialog.FolderName);
    }

    private void HelixOpen_Click(object sender, RoutedEventArgs e) =>
        MainWindow.OpenFolder(HelixManager.Instance.Folder);

    private void Search_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void Platform_Checked(object sender, RoutedEventArgs e)
    {
        _platform = (sender as FrameworkElement)?.Tag as string ?? "All";
        Refresh();
    }

    private void Drive_Checked(object sender, RoutedEventArgs e)
    {
        _drive = (sender as FrameworkElement)?.Tag as string ?? "";
        Refresh();
    }

    private bool Matches(object o)
    {
        if (o is not GameInfo g) return false;
        if (_platform != "All" && g.Platform != _platform) return false;
        if (_drive != "" && !g.Drive.Equals(_drive, StringComparison.OrdinalIgnoreCase)) return false;
        var text = SearchBox?.Text?.Trim() ?? "";
        return text == "" || g.Name.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private void Refresh()
    {
        if (_view == null) return;
        _view.Refresh();
        UpdateState();
    }

    private void RebuildDrives()
    {
        if (DrivesList == null) return;
        var drives = GameLibrary.Instance.Games
            .Select(g => g.Drive)
            .Where(d => d != "")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(d => d)
            .ToList();

        if (DrivesList.ItemsSource is List<string> old && old.SequenceEqual(drives)) return;
        DrivesList.ItemsSource = drives;

        if (_drive != "" && !drives.Contains(_drive, StringComparer.OrdinalIgnoreCase))
        {
            DriveAll.IsChecked = true;
            _drive = "";
            _view?.Refresh();
        }
    }

    private void UpdateState()
    {
        if (_view == null) return;
        int total = GameLibrary.Instance.Games.Count;
        int visible = _view.Cast<object>().Count();

        CountText.Text = total == 0 ? "" : Loc.Instance.Format("Library_Count", visible);
        EmptyState.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoResults.Visibility = total > 0 && visible == 0 ? Visibility.Visible : Visibility.Collapsed;
        GamesScroll.Visibility = visible > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
