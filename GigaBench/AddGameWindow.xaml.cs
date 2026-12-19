using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using GigaBench.Models;
using GigaBench.Services;

namespace GigaBench;

/// <summary>Adds a game the scan did not find: explains how to find its folder, then checks the folder.</summary>
public partial class AddGameWindow : Window
{
    private enum LineKind { Ok, Info, Warning, Error }

    private static readonly string[] TooBroadNames =
    {
        "common", "steamapps", "SteamLibrary", "Steam", "XboxGames", "Epic Games", "GOG Games",
        "GOG Galaxy", "Program Files", "Program Files (x86)", "Games",
    };

    private string _guide = "Steam";
    private GameInfo? _candidate;

    public AddGameWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.ApplyDark(this);
        Loc.Instance.PropertyChanged += OnLocChanged;
        Closed += (_, _) => Loc.Instance.PropertyChanged -= OnLocChanged;
        GuideSteam.IsChecked = true;
    }

    private void OnLocChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Loc.Language)) ShowGuide();
    }

    // ---------- Step 1: guide ----------

    private void Guide_Checked(object sender, RoutedEventArgs e)
    {
        _guide = (sender as FrameworkElement)?.Tag as string ?? "Steam";
        ShowGuide();
    }

    private void ShowGuide()
    {
        if (GuideText != null) GuideText.Text = Loc.Instance["Add_Guide_" + _guide];
    }

    // ---------- Step 2: folder ----------

    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.Instance["Add_Browse"] };
        if (dialog.ShowDialog(this) == true) await CheckFolder(dialog.FolderName);
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] items || items.Length == 0) return;
        var path = items[0];
        if (File.Exists(path)) path = Path.GetDirectoryName(path) ?? path;   // dropped the game's exe
        if (Directory.Exists(path)) await CheckFolder(path);
    }

    // ---------- Step 3: check ----------

    private async Task CheckFolder(string path)
    {
        var loc = Loc.Instance;
        var status = StatusService.Instance;

        _candidate = null;
        AddButton.IsEnabled = false;
        ResultLines.Children.Clear();
        NamePanel.Visibility = Visibility.Collapsed;
        ResultCard.Visibility = Visibility.Visible;
        FolderBox.Text = path;

        var trimmed = path.TrimEnd('\\');
        var folderName = Path.GetFileName(trimmed);
        bool isDriveRoot = string.Equals(Path.GetPathRoot(path)?.TrimEnd('\\'), trimmed, StringComparison.OrdinalIgnoreCase);

        if (isDriveRoot || TooBroadNames.Any(n => n.Equals(folderName, StringComparison.OrdinalIgnoreCase)))
        {
            AddLine(LineKind.Error, loc["Add_TooBroad"]);
            status.Warning(loc["Add_TooBroad"]);
            return;
        }

        var existing = GameLibrary.Instance.FindByFolder(path);
        if (existing != null)
        {
            AddLine(LineKind.Warning, loc.Format("Add_AlreadyIn", existing.Name));
            status.Warning(loc.Format("Add_AlreadyIn", existing.Name));
            return;
        }

        var game = new GameInfo
        {
            Id = "manual:" + trimmed.ToLowerInvariant(),
            Name = folderName,
            Platform = "Manual",
            InstallDir = trimmed,
        };

        status.Info(loc.Format("Add_Checking", folderName));
        status.SetBusy(true);
        try { await Task.Run(() => GameInspector.Inspect(game)); }
        finally { status.SetBusy(false); }

        if (game.ExePath == "")
        {
            AddLine(LineKind.Error, loc["Add_NoExe"]);
            status.Warning(loc["Add_NoExe"]);
            return;
        }

        NameBox.Text = game.Name;
        NamePanel.Visibility = Visibility.Visible;

        AddLine(LineKind.Ok, loc.Format("Add_ExeFound", Path.GetFileName(game.ExePath)));
        if (!string.Equals(game.ExeDir.TrimEnd('\\'), trimmed, StringComparison.OrdinalIgnoreCase))
            AddLine(LineKind.Info, loc.Format("Add_ExeDir", game.ExeDir));

        if (game.HasDlss) AddLine(LineKind.Ok, loc.Format("Add_HasDlss", game.DlssVersion));
        if (game.HasFsr) AddLine(LineKind.Ok, loc["Add_HasFsr"]);
        if (game.HasXess) AddLine(LineKind.Ok, loc["Add_HasXess"]);
        if (game.NoUpscaler) AddLine(LineKind.Warning, loc["Card_NoUpscaler_Tip"]);
        if (game.HasAntiCheat) AddLine(LineKind.Warning, loc["Card_AntiCheat_Tip"]);
        if (game.HelixInstalled) AddLine(LineKind.Info, loc["Add_HelixFound"]);

        _candidate = game;
        AddButton.IsEnabled = true;
        status.Success(loc.Format("Add_Ready", folderName));
    }

    private void AddLine(LineKind kind, string text)
    {
        var (glyph, color) = kind switch
        {
            LineKind.Ok => ("\uE73E", "#3DDC84"),
            LineKind.Warning => ("\uE7BA", "#FFB020"),
            LineKind.Error => ("\uEA39", "#FF5A5F"),
            _ => ("\uE946", "#00B4FF"),
        };

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = (FontFamily)FindResource("IconFont"),
            Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),
            Margin = new Thickness(0, 3, 10, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        ResultLines.Children.Add(row);
    }

    // ---------- Buttons ----------

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (_candidate == null) return;
        var name = NameBox.Text.Trim();
        if (name != "") _candidate.Name = name;

        GameLibrary.Instance.AddManual(_candidate);
        StatusService.Instance.Success(Loc.Instance.Format("Add_Added", _candidate.Name));
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
