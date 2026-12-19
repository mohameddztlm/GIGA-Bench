using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>Loads a game's cover art, or its exe icon when there is none. Safe on a background thread.</summary>
public static class GameImages
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    private static string CoversFolder => Path.Combine(SettingsService.DataFolder, "covers");

    public static (ImageSource? poster, ImageSource? icon) Load(GameInfo g)
    {
        try
        {
            var file = g.ImageFile;
            if (string.IsNullOrEmpty(file) || !File.Exists(file))
                file = GetSteamCover(g.SteamAppId);

            if (!string.IsNullOrEmpty(file) && File.Exists(file))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(file);
                bmp.DecodePixelWidth = 380;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.EndInit();
                bmp.Freeze();
                return (bmp, null);
            }
        }
        catch { }

        try
        {
            if (!string.IsNullOrEmpty(g.ExePath) && File.Exists(g.ExePath))
                return (null, IconFromExe(g.ExePath));
        }
        catch { }

        return (null, null);
    }

    /// <summary>
    /// When Steam has no cover saved on this PC, download the game's public cover from Steam once
    /// and keep it in %LocalAppData%\GIGA_Bench\covers.
    /// </summary>
    private static string GetSteamCover(string appId)
    {
        if (string.IsNullOrEmpty(appId)) return "";
        var target = Path.Combine(CoversFolder, appId + ".jpg");
        if (File.Exists(target)) return target;

        string[] urls =
        {
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_600x900_2x.jpg",
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_600x900.jpg",
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/header.jpg",
        };
        foreach (var url in urls)
        {
            try
            {
                var bytes = Http.GetByteArrayAsync(url).GetAwaiter().GetResult();
                if (bytes.Length < 1000) continue;
                Directory.CreateDirectory(CoversFolder);
                File.WriteAllBytes(target, bytes);
                return target;
            }
            catch { }
        }
        return "";
    }

    private static ImageSource? IconFromExe(string path)
    {
        // 256 px large icon, 16 px small icon
        int hr = SHDefExtractIcon(path, 0, 0, out var large, out var small, (16u << 16) | 256u);
        try
        {
            if (hr != 0 || large == IntPtr.Zero) return null;
            var src = Imaging.CreateBitmapSourceFromHIcon(large, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally
        {
            if (large != IntPtr.Zero) DestroyIcon(large);
            if (small != IntPtr.Zero) DestroyIcon(small);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHDefExtractIcon(string iconFile, int index, uint flags,
        out IntPtr largeIcon, out IntPtr smallIcon, uint iconSize);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
