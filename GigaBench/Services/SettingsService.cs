using System.IO;
using System.Text.Json;

namespace GigaBench.Services;

public sealed class AppSettings
{
    public string Language { get; set; } = "ar";
    public string ToolsFolder { get; set; } = "";
    public string HelixFolder { get; set; } = "";   // a HelixSR folder the user picked (empty = newest in ToolsFolder)
    public bool CheckUpdatesOnStart { get; set; } = true;
    public bool HideLaunchGuide { get; set; }
    public DateTime LastUpdateCheck { get; set; }
    public bool ShowOverlay { get; set; } = true;          // text inside the game (RTSS)
    // underosd = right under MSI Afterburner's text (RTSS stacks the programs' texts), topleft = fixed top left
    public string OverlayPlacement { get; set; } = "underosd";   // "don't show the launch steps again"
}

/// <summary>Settings saved to %LocalAppData%\GIGA_Bench\settings.json</summary>
public sealed class SettingsService
{
    public static SettingsService Instance { get; } = new();

    public static string DataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GIGA_Bench");

    private static string FilePath => Path.Combine(DataFolder, "settings.json");

    public AppSettings Current { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            Current = new AppSettings();
        }

        if (Current.Language is not ("ar" or "en")) Current.Language = "ar";
        if (string.IsNullOrWhiteSpace(Current.ToolsFolder))
            Current.ToolsFolder = Path.Combine(DataFolder, "tools");
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch (Exception ex)
        {
            StatusService.Instance.Error(Loc.Instance.Format("Status_SaveFailed", ex.Message));
        }
    }
}
