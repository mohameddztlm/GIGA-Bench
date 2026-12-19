using System.Windows;
using GigaBench.Services;

namespace GigaBench;

/// <summary>The short steps shown before a game starts: turn on an upscaler in the game, Insert menu.</summary>
public partial class LaunchGuideWindow : Window
{
    public bool DontShowAgain => DontShowBox.IsChecked == true;

    public LaunchGuideWindow(string qualityName)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.ApplyDark(this);
        Step3Text.Text = Loc.Instance.Format("Guide_Step3", qualityName);
    }

    private void Start_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
