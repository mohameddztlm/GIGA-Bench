using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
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
    private bool _wizardOpen;   // setup choices shown again after HelixSR is ready (e.g. to add Preset K)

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

        // First run: get HelixSR by itself. Building waits for the user's choices and consent.
        var h = HelixManager.Instance;
        if (h.Folder == "" && !h.IsBusy) await h.DownloadLatestAsync();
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
        bool showWizard = false;

        if (h.IsSetupRunning)
        {
            SetHelixIcon("\uE895", "#00B4FF");
            HelixTitle.Text = loc["Helix_Building_Title"];
            HelixText.Text = loc["Setup_Running_Text"];
            ShowButtons(main: false, existing: false, open: true);
        }
        else if (h.Folder == "" && h.IsBusy)
        {
            SetHelixIcon("\uE896", "#00B4FF");
            HelixTitle.Text = loc["Setup_Downloading_Title"];
            HelixText.Text = loc["Setup_Downloading_Text"];
            ShowButtons(main: false, existing: false, open: false);
        }
        else if (h.Folder == "")
        {
            SetHelixIcon("\uE7BA", "#FFB020");
            HelixTitle.Text = loc["Helix_NotReady_Title"];
            HelixText.Text = loc["Helix_NotReady_Text"];
            HelixMainButton.Content = loc["Helix_Prepare"];
            ShowButtons(main: true, existing: true, open: false);
        }
        else if (!h.IsBuilt)
        {
            SetHelixIcon("\uE7BA", "#FFB020");
            HelixTitle.Text = loc.Format("Helix_NotBuilt_Title", h.Version);
            HelixText.Text = loc["Setup_Wizard_Intro"];
            ShowButtons(main: false, existing: true, open: true);
            showWizard = true;
        }
        else
        {
            SetHelixIcon("\uE73E", "#3DDC84");
            HelixTitle.Text = loc.Format("Helix_Ready_Title", h.Version);
            HelixText.Text = h.HasPresetK ? loc["Helix_PresetK_Yes"] : loc["Helix_PresetK_No"];
            HelixMainButton.Content = loc[_wizardOpen ? "Add_Cancel" : "Helix_Rebuild"];
            ShowButtons(main: true, existing: false, open: true);
            showWizard = _wizardOpen;
        }

        HelixMainButton.IsEnabled = !busy;
        HelixExistingButton.IsEnabled = !busy;
        WizardPanel.Visibility = showWizard && !busy ? Visibility.Visible : Visibility.Collapsed;
        if (showWizard) UpdateWizard();

        QuestionPanel.Visibility = h.PendingQuestion != "" ? Visibility.Visible : Visibility.Collapsed;
        QuestionText.Text = h.PendingQuestion;
        QuestionContext.Text = h.PendingContext;

        UpdateGpuLine();
    }

    private void ShowButtons(bool main, bool existing, bool open)
    {
        HelixMainButton.Visibility = main ? Visibility.Visible : Visibility.Collapsed;
        HelixExistingButton.Visibility = existing ? Visibility.Visible : Visibility.Collapsed;
        HelixOpenButton.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateGpuLine()
    {
        var loc = Loc.Instance;
        if (Environment.OSVersion.Version.Major < 10)
        {
            GpuText.Text = loc["Gpu_WindowsOld"];
            GpuText.Foreground = MakeBrush("#FF5A5F");
            return;
        }

        var gpu = GpuDetector.Primary();
        if (gpu == null)
        {
            GpuText.Text = loc["Gpu_Unknown"];
            GpuText.Foreground = MakeBrush("#9A9AAE");
        }
        else
        {
            var support = gpu.Support;
            GpuText.Text = loc.Format("Gpu_Line", gpu.Name) + "  ·  " + loc["Gpu_" + support];
            GpuText.Foreground = MakeBrush(support switch
            {
                GpuSupport.Supported or GpuSupport.Supported32 => "#3DDC84",
                GpuSupport.Native or GpuSupport.MayWork => "#00B4FF",
                GpuSupport.Experimental => "#FFB020",
                GpuSupport.Unsupported => "#FF5A5F",
                _ => "#9A9AAE",
            });
        }
        LaptopText.Visibility = GpuDetector.IsHybridLaptop() ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateWizard()
    {
        var h = HelixManager.Instance;
        var loc = Loc.Instance;
        var gpu = GpuDetector.Primary();
        var support = gpu?.Support ?? GpuSupport.Unknown;
        var name = gpu?.Name ?? "";

        bool kAllowed = support is not (GpuSupport.Supported32 or GpuSupport.Unsupported);
        PresetKBox.IsEnabled = kAllowed && !h.HasPresetK;
        if (!kAllowed) PresetKBox.IsChecked = false;
        if (h.HasPresetK) PresetKBox.IsChecked = true;

        PresetKHint.Text = h.HasPresetK ? loc["Setup_PresetK_Built"] : support switch
        {
            GpuSupport.Supported32 or GpuSupport.Unsupported => loc.Format("Setup_PresetK_NotForGpu", name),
            GpuSupport.Experimental => loc.Format("Setup_PresetK_Experimental", name),
            GpuSupport.Native => loc["Setup_PresetK_Native"],
            _ => loc["Setup_PresetK_Optional"],
        };
        StartBuildButton.IsEnabled = ConsentBox.IsChecked == true;
    }

    private static SolidColorBrush MakeBrush(string color) =>
        new((Color)ColorConverter.ConvertFromString(color));

    private void SetHelixIcon(string glyph, string color)
    {
        HelixIcon.Text = glyph;
        HelixIcon.Foreground = MakeBrush(color);
    }

    private async void HelixMain_Click(object sender, RoutedEventArgs e)
    {
        var h = HelixManager.Instance;
        if (h.Folder == "")
        {
            await h.DownloadLatestAsync();   // the setup choices appear next
            return;
        }
        if (h.IsBuilt)
        {
            _wizardOpen = !_wizardOpen;      // show / hide the choices to run the setup again
            UpdateHelixBanner();
        }
    }

    private void Consent_Changed(object sender, RoutedEventArgs e)
    {
        if (StartBuildButton != null) StartBuildButton.IsEnabled = ConsentBox.IsChecked == true;
    }

    private async void StartBuild_Click(object sender, RoutedEventArgs e)
    {
        _wizardOpen = false;
        bool wantK = PresetKBox.IsChecked == true && PresetKBox.IsEnabled;
        bool consent = ConsentBox.IsChecked == true;
        ConsentBox.IsChecked = false;   // consent is asked again for every run
        await HelixManager.Instance.RunSetupAsync(wantK, consent);
    }

    private void QuestionYes_Click(object sender, RoutedEventArgs e) => HelixManager.Instance.AnswerQuestion(true);
    private void QuestionNo_Click(object sender, RoutedEventArgs e) => HelixManager.Instance.AnswerQuestion(false);

    private void Link_Navigate(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); }
        catch { }
        e.Handled = true;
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
