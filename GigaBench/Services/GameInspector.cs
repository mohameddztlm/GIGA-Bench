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
    };

    public static void Inspect(GameInfo g)
    {
        g.HasDlss = g.HasFsr = g.HasXess = g.HasAntiCheat = g.HelixInstalled = false;
        g.DlssVersion = "";
        g.AntiCheatName = "";

        string? bestExe = null;
        long bestScore = long.MinValue;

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
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestExe = file;
                    }
                }
            }
        }
        catch { }

        bool launcherExe = string.IsNullOrEmpty(g.ExePath) || !File.Exists(g.ExePath);
        bool shippingFound = bestExe != null && bestExe.Contains("-shipping", StringComparison.OrdinalIgnoreCase);
        if (launcherExe || shippingFound) g.ExePath = bestExe ?? "";

        g.ExeDir = g.ExePath == "" ? g.InstallDir : Path.GetDirectoryName(g.ExePath) ?? g.InstallDir;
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
