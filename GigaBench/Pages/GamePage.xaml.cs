using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GigaBench.Models;
using GigaBench.Services;

namespace GigaBench.Pages;

/// <summary>One game: what it supports, the checks before installing, install / remove HelixSR.</summary>
public partial class GamePage : UserControl
{
    private readonly GameInfo _game;
    private HelixInstaller.CheckResult? _check;
    private bool _working;
    private bool _loadingSettings;
    private bool _customOpen;   // the user chose "Custom" to see every setting

    public GamePage(GameInfo game)
    {
        _game = game;
        DataContext = game;
        InitializeComponent();

        Loc.Instance.PropertyChanged += OnLocChanged;
        HelixManager.Instance.PropertyChanged += OnHelixChanged;
        Unloaded += (_, _) =>
        {
            Loc.Instance.PropertyChanged -= OnLocChanged;
            HelixManager.Instance.PropertyChanged -= OnHelixChanged;
        };
        SetBackArrow();
        Loaded += async (_, _) => await RunChecks();
    }

    private void OnLocChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Loc.Language)) return;
        SetBackArrow();
        _ = RunChecks();
    }

    /// <summary>"Back" points right in Arabic (right-to-left) and left in English.</summary>
    private void SetBackArrow() => BackIcon.Text = Loc.Instance.Language == "ar" ? "\uE72A" : "\uE72B";

    private void OnHelixChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HelixManager.IsBuilt)) _ = RunChecks();
    }

    // ---------- Checks and state ----------

    private async Task RunChecks()
    {
        if (_working) return;
        _check = await Task.Run(() => HelixInstaller.Check(_game));

        CheckLines.Children.Clear();
        foreach (var line in _check.Lines) AddLine(line.Kind, line.Text);
        UpdateState();
    }

    private void UpdateState()
    {
        var loc = Loc.Instance;
        bool ours = HelixInstaller.IsInstalledByUs(_game);
        bool check = _check?.CanInstall == true;

        if (ours)
        {
            StateTitle.Text = loc["Game_State_Installed"];
            StateTitle.Foreground = MakeBrush("#3DDC84");
            StateText.Text = loc["Game_State_Installed_Text"];
        }
        else
        {
            StateTitle.Text = loc["Game_State_NotInstalled"];
            StateTitle.Foreground = (Brush)FindResource("Text");
            StateText.Text = check ? loc["Game_State_Ready_Text"] : loc["Game_State_Blocked_Text"];
        }

        LaunchButton.Visibility = ours ? Visibility.Visible : Visibility.Collapsed;
        SettingsCard.Visibility = ours ? Visibility.Visible : Visibility.Collapsed;
        if (ours) LoadSettings();
        InstallButton.Visibility = ours ? Visibility.Collapsed : Visibility.Visible;
        RemoveButton.Visibility = ours ? Visibility.Visible : Visibility.Collapsed;
        InstallButton.IsEnabled = check && !_working;
        RemoveButton.IsEnabled = !_working;
        AdminButton.Visibility = _check?.NeedsAdmin == true ? Visibility.Visible : Visibility.Collapsed;
        HowToCard.Visibility = ours ? Visibility.Visible : Visibility.Collapsed;
        ForgetButton.Visibility = _game.Platform == "Manual" && !ours ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddLine(HelixInstaller.CheckKind kind, string text)
    {
        var (glyph, color) = kind switch
        {
            HelixInstaller.CheckKind.Ok => ("\uE73E", "#3DDC84"),
            HelixInstaller.CheckKind.Warning => ("\uE7BA", "#FFB020"),
            HelixInstaller.CheckKind.Error => ("\uEA39", "#FF5A5F"),
            _ => ("\uE946", "#00B4FF"),
        };

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = (FontFamily)FindResource("IconFont"),
            Foreground = MakeBrush(color),
            Margin = new Thickness(0, 3, 10, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        CheckLines.Children.Add(row);
    }

    // ---------- Picture settings ----------

    private void LoadSettings()
    {
        _loadingSettings = true;
        try
        {
            var v = GameSettings.Read(_game);
            Select(ModelPanel, v.Model);
            Select(QualityPanel, v.Quality);
            Select(DeepReusePanel, v.DeepReuse);
            Select(Int8Panel, v.Int8);
            Select(ReflexPanel, v.Reflex);
            SharpOn.IsChecked = v.SharpnessOn;
            SharpSlider.Value = v.Sharpness;
            SharpSlider.IsEnabled = v.SharpnessOn;
            SharpValue.Text = v.Sharpness.ToString("0.00");

            var gpu = GpuDetector.Primary()?.Support ?? GpuSupport.Unknown;
            bool kBuilt = GameSettings.PresetKAvailable(_game);
            ModelK.IsEnabled = kBuilt && gpu != GpuSupport.Supported32 && gpu != GpuSupport.Unsupported;
            ModelHint.Text = !kBuilt ? Loc.Instance["Pic_K_NotBuilt"]
                           : !ModelK.IsEnabled ? Loc.Instance["Pic_K_NotForGpu"]
                           : Loc.Instance["Pic_Model_Hint"];
            QualityHint.Text = Loc.Instance["Pic_QH_" + v.Quality];

            var preset = GameSettings.MatchPreset(_game, v);
            if (!_customOpen || preset != "custom") Select(PresetPanel, _customOpen ? "custom" : preset);
            ShowPreset(_customOpen ? "custom" : preset);
        }
        catch (Exception ex)
        {
            StatusService.Instance.Warning(Loc.Instance.Format("Status_Error", ex.Message));
        }
        finally { _loadingSettings = false; }
    }

    private static void Select(Panel panel, string tag)
    {
        foreach (var rb in panel.Children.OfType<RadioButton>())
            rb.IsChecked = string.Equals(rb.Tag as string, tag, StringComparison.OrdinalIgnoreCase);
    }

    private static string TagOf(object sender) => (sender as FrameworkElement)?.Tag as string ?? "";

    private void Apply(Action change, string? label = null)
    {
        if (_loadingSettings) return;
        var loc = Loc.Instance;
        try
        {
            change();
            StatusService.Instance.Success(loc.Format("Pic_Saved", label ?? "", _game.Name));
            if (HelixInstaller.IsGameRunning(_game)) StatusService.Instance.Warning(loc["Pic_RestartNow"]);
        }
        catch (Exception ex)
        {
            StatusService.Instance.Error(loc.Format("Status_Error", ex.Message));
            LoadSettings();   // show what is really in the files
        }
    }

    private void ShowPreset(string key)
    {
        var loc = Loc.Instance;
        AdvancedPanel.Visibility = key == "custom" ? Visibility.Visible : Visibility.Collapsed;
        if (key == "custom") { PresetHint.Text = loc["PresetH_custom"]; return; }
        var p = GameSettings.PresetsFor(_game).First(x => x.Key == key);
        var model = loc[p.Model == "K" ? "Pic_ModelK" : "Pic_ModelE"];
        PresetHint.Text = loc["PresetH_" + key] + "\n" + loc.Format("PresetH_Details", model, p.Ratio.ToString("0.0#"), p.DeepReuse);
    }

    private void Preset_Checked(object sender, RoutedEventArgs e)
    {
        var tag = TagOf(sender);
        if (_loadingSettings) return;
        if (tag == "custom")
        {
            _customOpen = true;
            ShowPreset("custom");
            return;
        }
        _customOpen = false;
        Apply(() => GameSettings.ApplyPreset(_game, tag), Loc.Instance["Preset_" + tag]);
        LoadSettings();   // show the values the preset set
    }

    private void Model_Checked(object sender, RoutedEventArgs e)
    {
        var tag = TagOf(sender);
        Apply(() => GameSettings.SetModel(_game, tag), Loc.Instance["Pic_Model" + tag]);
    }

    private void Quality_Checked(object sender, RoutedEventArgs e)
    {
        var tag = TagOf(sender);
        if (!_loadingSettings) QualityHint.Text = Loc.Instance["Pic_QH_" + tag];
        Apply(() => GameSettings.SetQuality(_game, tag), Loc.Instance["Pic_Q_" + tag]);
    }

    private void Sharp_Changed(object sender, RoutedEventArgs e)
    {
        if (SharpSlider == null) return;
        bool on = SharpOn.IsChecked == true;
        SharpSlider.IsEnabled = on;
        Apply(() => GameSettings.SetSharpness(_game, on, SharpSlider.Value), Loc.Instance["Pic_Sharpness"]);
    }

    private void SharpSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (SharpValue != null) SharpValue.Text = e.NewValue.ToString("0.00");
    }

    private void SharpSlider_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e) =>
        Apply(() => GameSettings.SetSharpness(_game, SharpOn.IsChecked == true, SharpSlider.Value), Loc.Instance["Pic_Sharpness"]);

    private void DeepReuse_Checked(object sender, RoutedEventArgs e)
    {
        var tag = TagOf(sender);
        Apply(() => GameSettings.SetDeepReuse(_game, tag), "DeepReuse");
    }

    private void Int8_Checked(object sender, RoutedEventArgs e)
    {
        var tag = TagOf(sender);
        Apply(() => GameSettings.SetInt8(_game, tag), "Int8");
    }

    private void Reflex_Checked(object sender, RoutedEventArgs e)
    {
        var tag = TagOf(sender);
        Apply(() => GameSettings.SetReflex(_game, tag), "Reflex");
    }

    private void Launch_Click(object sender, RoutedEventArgs e)
    {
        var settings = SettingsService.Instance;
        if (!settings.Current.HideLaunchGuide)
        {
            var quality = Loc.Instance["Pic_Q_" + GameSettings.Read(_game).Quality];
            var guide = new LaunchGuideWindow(quality) { Owner = Window.GetWindow(this) };
            if (guide.ShowDialog() != true) return;
            if (guide.DontShowAgain)
            {
                settings.Current.HideLaunchGuide = true;
                settings.Save();
            }
        }
        try
        {
            GameSettings.Launch(_game);
            StatusService.Instance.Info(Loc.Instance.Format("Game_Launched", _game.Name));
        }
        catch (Exception ex)
        {
            StatusService.Instance.Error(Loc.Instance.Format("Status_Error", ex.Message));
        }
    }

    private static SolidColorBrush MakeBrush(string color) =>
        new((Color)ColorConverter.ConvertFromString(color));

    // ---------- Buttons ----------

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        var loc = Loc.Instance;
        var status = StatusService.Instance;

        await RunChecks();
        if (_check == null || !_check.CanInstall)
        {
            status.Warning(loc["Game_State_Blocked_Text"]);
            return;
        }

        if (_check.HasAntiCheat)
        {
            var answer = MessageBox.Show(Window.GetWindow(this),
                loc.Format("Game_AntiCheat_Confirm", _game.AntiCheatName), loc["Game_AntiCheat_Title"],
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No, MessageOptions());
            if (answer != MessageBoxResult.Yes) return;
        }

        _working = true;
        UpdateState();
        status.SetBusy(true);
        status.Info(loc.Format("Install_Start", _game.Name));
        try
        {
            await Task.Run(() => HelixInstaller.Install(_game));
            status.Success(loc.Format("Install_Done", _game.Name));
        }
        catch (Exception ex)
        {
            status.Error(loc.Format("Install_Failed", ex.Message));
            var answer = MessageBox.Show(Window.GetWindow(this), loc.Format("Rep_AskAfterError", loc.Format("Install_Failed", ex.Message)),
                loc["Error_Title"], MessageBoxButton.YesNo, MessageBoxImage.Error, MessageBoxResult.No, MessageOptions());
            if (answer == MessageBoxResult.Yes) ReportWindow.Open("Install failed: " + ex.Message, ex, _game);
        }
        finally
        {
            status.SetBusy(false);
            _working = false;
            await RunChecks();
        }
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        var loc = Loc.Instance;
        var status = StatusService.Instance;

        if (HelixInstaller.IsGameRunning(_game))
        {
            status.Warning(loc["Check_Running"]);
            return;
        }

        _working = true;
        UpdateState();
        status.SetBusy(true);
        try
        {
            await Task.Run(() => HelixInstaller.Remove(_game));
            status.Success(loc.Format("Remove_Done", _game.Name));
        }
        catch (Exception ex)
        {
            status.Error(loc.Format("Remove_Failed", ex.Message));
            var answer = MessageBox.Show(Window.GetWindow(this), loc.Format("Rep_AskAfterError", loc.Format("Remove_Failed", ex.Message)),
                loc["Error_Title"], MessageBoxButton.YesNo, MessageBoxImage.Error, MessageBoxResult.No, MessageOptions());
            if (answer == MessageBoxResult.Yes) ReportWindow.Open("Remove failed: " + ex.Message, ex, _game);
        }
        finally
        {
            status.SetBusy(false);
            _working = false;
            await RunChecks();
        }
    }

    private void Admin_Click(object sender, RoutedEventArgs e)
    {
        if (!HelixInstaller.RestartAsAdmin())
            StatusService.Instance.Warning(Loc.Instance["Game_AdminDeclined"]);
    }

    private async void Recheck_Click(object sender, RoutedEventArgs e)
    {
        StatusService.Instance.SetBusy(true);
        try
        {
            await Task.Run(() => GameInspector.Inspect(_game));
            _game.NotifyChanged();
            GameLibrary.Instance.SaveCache();
            await RunChecks();
            StatusService.Instance.Info(Loc.Instance.Format("Game_Rechecked", _game.Name));
        }
        finally { StatusService.Instance.SetBusy(false); }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => MainWindow.OpenFolder(_game.ExeDir);

    private void Report_Click(object sender, RoutedEventArgs e) =>
        ReportWindow.Open("Problem with " + _game.Name, null, _game);

    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        GameLibrary.Instance.Games.Remove(_game);
        GameLibrary.Instance.SaveCache();
        StatusService.Instance.Info(Loc.Instance.Format("Game_Forgotten", _game.Name));
        Back_Click(sender, e);
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main) main.ShowLibrary();
    }

    private static MessageBoxOptions MessageOptions() =>
        Loc.Instance.Language == "ar" ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : MessageBoxOptions.None;
}
