using System.ComponentModel;
using System.IO;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace GigaBench.Models;

/// <summary>One game found on the PC (or added by hand).</summary>
public sealed class GameInfo : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Platform { get; set; } = "";      // Steam, Epic, GOG, Xbox, Manual
    public string InstallDir { get; set; } = "";
    public string ExePath { get; set; } = "";
    public string ExeDir { get; set; } = "";        // where HelixSR files go (next to the game exe)
    public string SteamAppId { get; set; } = "";
    public string ImageFile { get; set; } = "";     // local cover image, if the launcher has one

    public bool HasDlss { get; set; }
    public string DlssVersion { get; set; } = "";
    public bool HasFsr { get; set; }
    public bool HasXess { get; set; }
    public bool HasAntiCheat { get; set; }
    public string AntiCheatName { get; set; } = "";
    public bool HelixInstalled { get; set; }

    [JsonIgnore]
    public bool NoUpscaler => !HasDlss && !HasFsr && !HasXess;

    [JsonIgnore]
    public string Drive
    {
        get
        {
            try { return Path.GetPathRoot(InstallDir)?.TrimEnd('\\').ToUpperInvariant() ?? ""; }
            catch { return ""; }
        }
    }

    /// <summary>Refreshes everything shown for this game (after install / remove).</summary>
    public void NotifyChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    private ImageSource? _posterImage;
    private ImageSource? _iconImage;

    /// <summary>Cover art from the launcher (fills the card).</summary>
    [JsonIgnore]
    public ImageSource? PosterImage
    {
        get => _posterImage;
        set { _posterImage = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PosterImage))); }
    }

    /// <summary>The game's exe icon, used when there is no cover art.</summary>
    [JsonIgnore]
    public ImageSource? IconImage
    {
        get => _iconImage;
        set { _iconImage = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IconImage))); }
    }
}
