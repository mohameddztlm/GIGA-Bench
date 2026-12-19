using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>Finds installed games in Steam, Epic, GOG and Xbox. Reads only local files and registry.</summary>
public static class GameScanner
{
    private static readonly string[] SteamSkip =
    {
        "Steamworks Common Redistributables", "Proton", "Steam Linux Runtime", "SteamVR",
        "Soundtrack", "Dedicated Server", "Wallpaper Engine",
    };

    // ---------------- Steam ----------------

    public static List<GameInfo> ScanSteam()
    {
        var list = new List<GameInfo>();
        var steam = FindSteamPath();
        if (steam == null) return list;

        var libraries = new List<string> { steam };
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"(.+?)\"", RegexOptions.IgnoreCase))
                libraries.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
        }

        // Libraries on every drive, also ones Steam lost track of (after reinstalling Steam or Windows)
        foreach (var drive in FixedDrives())
        {
            foreach (var sub in new[] { "SteamLibrary", "Steam", @"Games\SteamLibrary", @"Games\Steam",
                                         @"Program Files (x86)\Steam", @"Program Files\Steam" })
                libraries.Add(Path.Combine(drive, sub));
        }

        foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) continue;

            foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                try
                {
                    var text = File.ReadAllText(acf);
                    var id = VdfValue(text, "appid");
                    var name = VdfValue(text, "name");
                    var dirName = VdfValue(text, "installdir");
                    if (id == "" || dirName == "" || id == "228980") continue;
                    if (SteamSkip.Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase))) continue;

                    var dir = Path.Combine(apps, "common", dirName);
                    if (!Directory.Exists(dir)) continue;

                    list.Add(new GameInfo
                    {
                        Id = "steam:" + id,
                        Name = name == "" ? dirName : name,
                        Platform = "Steam",
                        InstallDir = dir,
                        SteamAppId = id,
                        ImageFile = FindSteamImage(steam, id),
                    });
                }
                catch { }
            }
        }
        return list;
    }

    private static string? FindSteamPath()
    {
        var p = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (string.IsNullOrEmpty(p))
            p = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string;
        if (string.IsNullOrEmpty(p))
            p = @"C:\Program Files (x86)\Steam";
        p = p.Replace('/', '\\');
        return Directory.Exists(p) ? p : null;
    }

    private static string VdfValue(string text, string key)
    {
        var m = Regex.Match(text, "\"" + key + "\"\\s+\"(.*?)\"", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Replace("\\\\", "\\") : "";
    }

    /// <summary>Steam keeps cover art in appcache\librarycache (old flat names, or one folder per game).</summary>
    private static string FindSteamImage(string steam, string appId)
    {
        var cache = Path.Combine(steam, "appcache", "librarycache");
        string[] flat =
        {
            $"{appId}_library_600x900_2x.jpg", $"{appId}_library_600x900.jpg", $"{appId}_header.jpg",
        };
        foreach (var f in flat)
        {
            var p = Path.Combine(cache, f);
            if (File.Exists(p)) return p;
        }

        var dir = Path.Combine(cache, appId);
        if (!Directory.Exists(dir)) return "";
        try
        {
            var files = Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .ToList();
            string? Pick(string start) => files.FirstOrDefault(f =>
                Path.GetFileName(f).StartsWith(start, StringComparison.OrdinalIgnoreCase));
            return Pick("library_600x900") ?? Pick("header") ?? Pick("library_capsule") ?? "";
        }
        catch { return ""; }
    }

    private static IEnumerable<string> FixedDrives()
    {
        foreach (var d in DriveInfo.GetDrives())
        {
            bool ok;
            try { ok = d.DriveType == DriveType.Fixed && d.IsReady; } catch { ok = false; }
            if (ok) yield return d.RootDirectory.FullName;
        }
    }

    // ---------------- Other folders (games without a launcher, EA, Ubisoft, Rockstar, Amazon...) ----------------

    private static readonly string[] GameContainers =
    {
        "Games", "GOG Games", "EA Games", "Epic Games",
        @"Program Files\EA Games", @"Program Files\Electronic Arts", @"Program Files (x86)\Origin Games",
        @"Program Files\Epic Games", @"Program Files\Rockstar Games", @"Program Files\Amazon Games\Library",
        @"Amazon Games\Library", @"Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games",
        @"Program Files\Ubisoft\Ubisoft Game Launcher\games",
    };

    private static readonly string[] NotGameFolders =
    {
        "SteamLibrary", "Steam", "Launcher", "DirectXRedist", "Epic Online Services", "Quixel Bridge",
        "Ubisoft Game Launcher", "EA Desktop", "XboxGames", "GOG Galaxy", "Rockstar Games Launcher", "Social Club",
    };

    /// <summary>
    /// Game folders that no launcher lists: every child of the usual game folders on every drive
    /// that looks like a game (an upscaler DLL next to an exe, or an Unreal -Shipping exe).
    /// </summary>
    public static List<GameInfo> ScanOtherFolders()
    {
        var list = new List<GameInfo>();
        foreach (var drive in FixedDrives())
        {
            foreach (var container in GameContainers)
            {
                var dir = Path.Combine(drive, container);
                if (!Directory.Exists(dir)) continue;
                IEnumerable<string> children;
                try { children = Directory.EnumerateDirectories(dir).ToList(); } catch { continue; }

                foreach (var child in children)
                {
                    var name = Path.GetFileName(child);
                    if (NotGameFolders.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
                    if (name.StartsWith("UE_", StringComparison.OrdinalIgnoreCase)) continue;   // Unreal Engine itself
                    if (!LooksLikeGame(child)) continue;

                    list.Add(new GameInfo
                    {
                        Id = "other:" + child.ToLowerInvariant(),
                        Name = name,
                        Platform = "Other",
                        InstallDir = child,
                    });
                }
            }
        }
        return list;
    }

    /// <summary>An exe plus an upscaler DLL, or an Unreal -Shipping exe; not an editor.</summary>
    public static bool LooksLikeGame(string dir)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = 8,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
        };
        bool hasExe = false, hasUpscaler = false;
        int count = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*", options))
            {
                if (++count > 40_000) break;
                var name = Path.GetFileName(file).ToLowerInvariant();
                if (name is "unrealeditor.exe" or "ue4editor.exe" or "blender.exe") return false;
                if (name.EndsWith(".exe"))
                {
                    hasExe = true;
                    if (name.Contains("-shipping")) return true;
                }
                else if (name == "nvngx_dlss.dll" || name.StartsWith("libxess") ||
                         name.StartsWith("amd_fidelityfx") || name.StartsWith("ffx_fsr"))
                {
                    hasUpscaler = true;
                }
                if (hasExe && hasUpscaler) return true;
            }
        }
        catch { }
        return false;
    }

    // ---------------- Epic ----------------

    public static List<GameInfo> ScanEpic()
    {
        var list = new List<GameInfo>();
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(dir)) return list;

        foreach (var file in Directory.EnumerateFiles(dir, "*.item"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;

                string Str(string key) =>
                    root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

                if (root.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.ValueKind == JsonValueKind.True)
                    continue;
                if (root.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array &&
                    !cats.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String && c.GetString() == "games"))
                    continue;

                var location = Str("InstallLocation");
                if (!Directory.Exists(location)) continue;
                var exe = Str("LaunchExecutable");

                list.Add(new GameInfo
                {
                    Id = "epic:" + Str("AppName"),
                    Name = Str("DisplayName") is { Length: > 0 } n ? n : Path.GetFileName(location),
                    Platform = "Epic",
                    InstallDir = location,
                    ExePath = exe == "" ? "" : Path.Combine(location, exe.Replace('/', '\\')),
                });
            }
            catch { }
        }
        return list;
    }

    // ---------------- GOG ----------------

    public static List<GameInfo> ScanGog()
    {
        var list = new List<GameInfo>();
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        if (key == null) return list;

        foreach (var sub in key.GetSubKeyNames())
        {
            try
            {
                using var k = key.OpenSubKey(sub);
                if (k == null) continue;
                var path = k.GetValue("path") as string ?? "";
                if (!Directory.Exists(path)) continue;
                var exe = k.GetValue("exe") as string ?? "";

                list.Add(new GameInfo
                {
                    Id = "gog:" + sub,
                    Name = k.GetValue("gameName") as string ?? Path.GetFileName(path),
                    Platform = "GOG",
                    InstallDir = path,
                    ExePath = File.Exists(exe) ? exe : "",
                });
            }
            catch { }
        }
        return list;
    }

    // ---------------- Xbox / Microsoft Store ----------------

    public static List<GameInfo> ScanXbox()
    {
        var list = new List<GameInfo>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                var root = Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                if (!Directory.Exists(root)) continue;

                foreach (var gameDir in Directory.EnumerateDirectories(root))
                {
                    var name = Path.GetFileName(gameDir);
                    if (name.Equals("GameSave", StringComparison.OrdinalIgnoreCase)) continue;
                    var content = Path.Combine(gameDir, "Content");

                    list.Add(new GameInfo
                    {
                        Id = "xbox:" + name,
                        Name = name,
                        Platform = "Xbox",
                        InstallDir = Directory.Exists(content) ? content : gameDir,
                    });
                }
            }
            catch { }
        }
        return list;
    }
}
