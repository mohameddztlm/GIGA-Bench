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
            MessageBox.Show(Window.GetWindow(this), loc.Format("Install_Failed", ex.Message), loc["Error_Title"],
                MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageOptions());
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
