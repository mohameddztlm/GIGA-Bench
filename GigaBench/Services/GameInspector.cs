using System.Diagnostics;
using System.IO;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>
/// Looks inside a game folder: which upscalers it ships (DLSS / FSR / XeSS), anti-cheat,
/// whether HelixSR is already installed, and which exe is the real game (HelixSR goes next to it).
/// </summary>
public static class GameInspector
{
    private static readonly HashSet<string> FsrDlls = new(StringComparer.OrdinalIgnoreCase)
    {
        "amd_fidelityfx_dx12.dll", "amd_fidelityfx_vk.dll", "amd_fidelityfx_upscaler_dx12.dll",
        "ffx_fsr3upscaler_x64.dll", "ffx_fsr3_x64.dll", "ffx_fsr2_api_x64.dll", "ffx_fsr2_api_dx12_x64.dll",
    };

    private static readonly HashSet<string> XessDlls = new(StringComparer.OrdinalIgnoreCase)
    {
        "libxess.dll", "libxess_dx11.dll",
    };

    private static readonly string[] ExeSkip =
    {
        "unins", "crash", "report", "redist", "setup", "dxsetup", "prereq", "cefprocess", "helper",
        "easyanticheat", "start_protected", "battleye", "beservice", "launcherpatcher", "dotnet",
        "uninstall", "quicksfv", "touchup", "cleanup", "vc_", "dxwebsetup", "ue4prereq",
        "vconsole", "dedicated", "server", "editor", "benchmark", "configtool", "settings",
    };

    // Games whose anti-cheat (e.g. Valve VAC) leaves no files to detect: Steam app id -> name
    private static readonly Dictionary<string, string> KnownAntiCheat = new()
    {
        ["730"] = "VAC", ["570"] = "VAC", ["440"] = "VAC", ["1422450"] = "VAC",
    };

    public static void Inspect(GameInfo g)
    {
        var gameKey = Simplify(g.Name);
        var folderKey = Simplify(Path.GetFileName(g.InstallDir.TrimEnd('\\')));
        g.HasDlss = g.HasFsr = g.HasXess = g.HasAntiCheat = g.HelixInstalled = false;
        g.DlssVersion = "";
        g.AntiCheatName = "";

        var candidates = new List<(string path, long score)>();
        var projectDirs = new List<string>();   // folders with a .uproject = Unreal project, not the exported game

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = 10,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
        };

        try
        {
            int count = 0;
            foreach (var file in Directory.EnumerateFiles(g.InstallDir, "*", options))
            {
                if (++count > 300_000) break;
                var name = Path.GetFileName(file);
                var lowerPath = file.ToLowerInvariant();
                var lowerName = name.ToLowerInvariant();

                if (lowerPath.Contains("\\easyanticheat\\") || lowerName.StartsWith("easyanticheat"))
                {
                    g.HasAntiCheat = true;
                    g.AntiCheatName = "EasyAntiCheat";
                }
                else if (lowerPath.Contains("\\battleye\\") || lowerName.StartsWith("beclient") || lowerName.StartsWith("beservice"))
                {
                    g.HasAntiCheat = true;
                    g.AntiCheatName = "BattlEye";
                }
                else if (lowerPath.Contains("\\vanguard\\") || lowerPath.Contains("\\punkbuster\\") ||
                         lowerPath.Contains("\\nprotect\\") || lowerPath.Contains("\\xigncode"))
                {
                    g.HasAntiCheat = true;
                    g.AntiCheatName = lowerPath.Contains("vanguard") ? "Vanguard"
                                    : lowerPath.Contains("punkbuster") ? "PunkBuster"
                                    : lowerPath.Contains("nprotect") ? "nProtect" : "XIGNCODE";
                }

                if (lowerName == "nvngx_dlss.dll")
                {
                    g.HasDlss = true;
                    if (g.DlssVersion == "") g.DlssVersion = FileVersion(file);
                }
                else if (FsrDlls.Contains(name))
                {
                    g.HasFsr = true;
                }
                else if (XessDlls.Contains(name))
                {
                    g.HasXess = true;
                }
                else if (lowerName == "giga_helixsr_installed.txt" || lowerPath.EndsWith("\\helixsr\\helixsr.dll"))
                {
                    g.HelixInstalled = true;
                }
                else if (lowerName.EndsWith(".exe"))
                {
                    if (ExeSkip.Any(s => lowerName.Contains(s))) continue;
                    long score;
                    try { score = new FileInfo(file).Length; } catch { continue; }
                    if (lowerName.Contains("-shipping")) score += 1L << 40;          // Unreal Engine game exe
                    if (lowerPath.Contains("\\binaries\\win64\\")) score += 1L << 38;
                    if (NameMatches(Path.GetFileNameWithoutExtension(name), gameKey, folderKey)) score += 1L << 39;
                    // Exported (packaged) Unreal builds
                    if (lowerPath.Contains("\\build\\windows") || lowerPath.Contains("windowsnoeditor") ||
                        lowerPath.Contains("\\stagedbuilds\\") || lowerPath.Contains("\\packaged"))
                        score += 1L << 41;
                    candidates.Add((file, score));
                }
                else if (lowerName.EndsWith(".uproject"))
                {
                    projectDirs.Add(Path.GetDirectoryName(lowerPath) + "\\binaries\\");
                }
            }
        }
        catch { }

        // An exe inside an Unreal project's own Binaries folder is the editor/dev build: last choice
        string? bestExe = candidates
            .Select(c => (c.path, score: projectDirs.Any(d => c.path.ToLowerInvariant().StartsWith(d)) ? c.score - (1L << 42) : c.score))
            .OrderByDescending(c => c.score)
            .Select(c => c.path)
            .FirstOrDefault();

        if (!g.HasAntiCheat && KnownAntiCheat.TryGetValue(g.SteamAppId, out var ac))
        {
            g.HasAntiCheat = true;
            g.AntiCheatName = ac;
        }

        bool launcherExe = string.IsNullOrEmpty(g.ExePath) || !File.Exists(g.ExePath);
        bool shippingFound = bestExe != null && bestExe.Contains("-shipping", StringComparison.OrdinalIgnoreCase);
        if (launcherExe || shippingFound) g.ExePath = bestExe ?? "";

        g.ExeDir = g.ExePath == "" ? g.InstallDir : Path.GetDirectoryName(g.ExePath) ?? g.InstallDir;
    }

    /// <summary>Keeps only letters and digits, lower case: "Counter-Strike 2" -> "counterstrike2".</summary>
    private static string Simplify(string text) =>
        new string(text.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static bool NameMatches(string exeName, string gameKey, string folderKey)
    {
        var exe = Simplify(exeName.Replace("-Win64-Shipping", "", StringComparison.OrdinalIgnoreCase));
        if (exe.Length < 3) return false;
        foreach (var key in new[] { gameKey, folderKey })
        {
            if (key.Length < 3) continue;
            if (key.Contains(exe) || exe.Contains(key)) return true;
            if (key.Length >= 5 && exe.Length >= 5 && key[..5] == exe[..5]) return true;
        }
        return false;
    }

    private static string FileVersion(string file)
    {
        try
        {
            var v = FileVersionInfo.GetVersionInfo(file);
            return $"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}";
        }
        catch { return ""; }
    }
}
