using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>
/// Builds a problem report for GitHub: versions, Windows, GPU, CPU, the game, and the end of every log,
/// with the user's name removed from paths. A zip with the full logs is saved, and GitHub's "new issue"
/// page opens with the form already filled in. Nothing is sent without the user pressing Submit on GitHub.
/// </summary>
public static class ReportService
{
    public sealed class Report
    {
        public string Title { get; set; } = "";
        public string Text { get; set; } = "";       // everything, shown to the user before sending
        public string LogTail { get; set; } = "";    // short part for the issue form
        public string ZipPath { get; set; } = "";
        public GameInfo? Game { get; set; }
    }

    public static Report Create(string context, Exception? error = null, GameInfo? game = null)
    {
        var sb = new StringBuilder();
        var gpu = GpuDetector.Primary();

        sb.AppendLine("## What happened");
        sb.AppendLine(context);
        if (error != null)
        {
            sb.AppendLine();
            sb.AppendLine("Error: " + error.GetType().Name + ": " + error.Message);
            sb.AppendLine(error.StackTrace ?? "");
        }

        sb.AppendLine();
        sb.AppendLine("## System");
        sb.AppendLine($"GIGA Bench: {App.Version}");
        sb.AppendLine($"HelixSR: {(HelixManager.Instance.Version == "" ? "not downloaded" : HelixManager.Instance.Version)} (built: {HelixManager.Instance.IsBuilt}, Preset K: {HelixManager.Instance.HasPresetK})");
        sb.AppendLine($"Windows: {RuntimeInformation.OSDescription} ({Environment.OSVersion.Version})");
        sb.AppendLine($"CPU: {CpuName()}");
        sb.AppendLine($"RAM: {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024 * 1024.0):0.0} GB");
        foreach (var a in GpuDetector.GetAdapters())
            sb.AppendLine($"GPU: {a.Name} | driver {a.DriverVersion} | {a.MemoryBytes / (1024 * 1024)} MB | {(a.IsIntegrated ? "integrated" : "dedicated")} | support {a.Support}");
        sb.AppendLine($"Laptop with two GPUs: {GpuDetector.IsHybridLaptop()}");
        sb.AppendLine($"RTSS: {RtssOsd.GetState()}");
        sb.AppendLine($"Language: {Loc.Instance.Language}");

        if (game != null)
        {
            sb.AppendLine();
            sb.AppendLine("## Game");
            sb.AppendLine($"Name: {game.Name} ({game.Platform})");
            sb.AppendLine($"Exe: {game.ExePath}");
            sb.AppendLine($"DLSS: {game.HasDlss} {game.DlssVersion} | FSR: {game.HasFsr} | XeSS: {game.HasXess} | Anti-cheat: {game.AntiCheatName}");
            sb.AppendLine($"HelixSR from GIGA Bench: {HelixInstaller.IsInstalledByUs(game)} (version {HelixInstaller.InstalledVersion(game)})");
            try
            {
                var v = GameSettings.Read(game);
                sb.AppendLine($"Settings: model {v.Model}, ratio {v.Ratio}, DeepReuse {v.DeepReuse}, Int8 {v.Int8}, sharpness {(v.SharpnessOn ? v.Sharpness : -1)}, Reflex {v.Reflex}, NetworkResolution {v.NetworkResolution}");
            }
            catch { }
        }

        var toolLog = Tail(LatestFile(StatusService.Instance.LogFolder, "giga_*.log"), 100);
        sb.AppendLine();
        sb.AppendLine("## GIGA Bench log (last lines)");
        sb.AppendLine(toolLog);

        var setupLog = LatestFile(StatusService.Instance.LogFolder, "helixsr_setup_*.log");
        if (setupLog != "")
        {
            sb.AppendLine();
            sb.AppendLine("## HelixSR setup log (last lines)");
            sb.AppendLine(Tail(setupLog, 60));
        }

        string gameHelixLog = "", gameOptiLog = "";
        if (game != null && Directory.Exists(game.ExeDir))
        {
            gameHelixLog = Path.Combine(game.ExeDir, "HelixSR", "helixsr.log");
            gameOptiLog = Path.Combine(game.ExeDir, "OptiScaler.log");
            if (File.Exists(gameHelixLog))
            {
                sb.AppendLine();
                sb.AppendLine("## helixsr.log (last lines)");
                sb.AppendLine(Tail(gameHelixLog, 60));
            }
            if (File.Exists(gameOptiLog))
            {
                sb.AppendLine();
                sb.AppendLine("## OptiScaler.log (last lines)");
                sb.AppendLine(Tail(gameOptiLog, 60));
            }
        }

        var report = new Report
        {
            Title = (game != null ? $"[{game.Name}] " : "") + FirstLine(context),
            Text = Anonymize(sb.ToString()),
            LogTail = Anonymize(Tail(LatestFile(StatusService.Instance.LogFolder, "giga_*.log"), 30)),
            Game = game,
        };
        report.ZipPath = SaveZip(report, new[] { setupLog, gameHelixLog, gameOptiLog, LatestFile(StatusService.Instance.LogFolder, "giga_*.log") });
        return report;
    }

    /// <summary>GitHub's new-issue page with the bug report form filled in (fields of .github/ISSUE_TEMPLATE/bug_report.yml).</summary>
    public static string IssueUrl(Report r, string userText)
    {
        var gpu = GpuDetector.Primary();
        string Q(string s, int max) => Uri.EscapeDataString(s.Length > max ? s[..max] : s);
        var what = (userText.Trim() == "" ? "" : userText.Trim() + "\n\n") +
                   "Full report and logs: attached zip (drag it here).";
        var url = $"https://github.com/{UpdateService.GigaRepo}/issues/new?template=bug_report.yml" +
                  $"&title={Q(r.Title, 120)}" +
                  $"&what={Q(Anonymize(what), 1500)}" +
                  $"&game={Q(r.Game != null ? $"{r.Game.Name} ({r.Game.Platform})" : "", 120)}" +
                  $"&gpu={Q(gpu != null ? $"{gpu.Name}, driver {gpu.DriverVersion}" : "", 160)}" +
                  $"&versions={Q($"GIGA Bench {App.Version}, HelixSR {HelixManager.Instance.Version}", 120)}" +
                  $"&log={Q(r.LogTail, 2500)}";
        return url;
    }

    public static void OpenIssue(Report r, string userText)
    {
        try { Process.Start(new ProcessStartInfo(IssueUrl(r, userText)) { UseShellExecute = true }); } catch { }
        try
        {
            if (File.Exists(r.ZipPath))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{r.ZipPath}\"") { UseShellExecute = true });
        }
        catch { }
    }

    // ---------------- Helpers ----------------

    private static string SaveZip(Report r, IEnumerable<string> logs)
    {
        try
        {
            var folder = Path.Combine(StatusService.Instance.LogFolder, "reports");
            Directory.CreateDirectory(folder);
            var zip = Path.Combine(folder, $"GIGA_report_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.zip");
            using var archive = ZipFile.Open(zip, ZipArchiveMode.Create);
            AddText(archive, "report.txt", r.Text);
            foreach (var log in logs.Where(l => l != "" && File.Exists(l)).Distinct())
            {
                var name = log.EndsWith("OptiScaler.log", StringComparison.OrdinalIgnoreCase) ? "OptiScaler.log" : Path.GetFileName(log);
                AddText(archive, name, Anonymize(ReadShared(log)));
            }
            return zip;
        }
        catch { return ""; }
    }

    private static void AddText(ZipArchive archive, string name, string text)
    {
        var entry = archive.CreateEntry(name);
        using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        w.Write(text);
    }

    /// <summary>Removes the Windows user name (paths like C:\Users\Name\...).</summary>
    public static string Anonymize(string text)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var user = Environment.UserName;
        if (profile.Length > 3) text = text.Replace(profile, @"C:\Users\<user>", StringComparison.OrdinalIgnoreCase);
        if (user.Length > 2) text = System.Text.RegularExpressions.Regex.Replace(text, @"\b" + System.Text.RegularExpressions.Regex.Escape(user) + @"\b", "<user>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return text;
    }

    private static string LatestFile(string folder, string pattern)
    {
        try
        {
            return Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, pattern).OrderByDescending(File.GetLastWriteTime).FirstOrDefault() ?? ""
                : "";
        }
        catch { return ""; }
    }

    private static string ReadShared(string file)
    {
        using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(fs);
        return r.ReadToEnd();
    }

    private static string Tail(string file, int lines)
    {
        try
        {
            if (file == "" || !File.Exists(file)) return "";
            var all = ReadShared(file).Replace("\r", "").Split('\n');
            return string.Join("\n", all.Skip(Math.Max(0, all.Length - lines)));
        }
        catch { return ""; }
    }

    private static string FirstLine(string s)
    {
        var line = s.Replace("\r", "").Split('\n').FirstOrDefault()?.Trim() ?? "";
        return line.Length > 90 ? line[..90] : line;
    }

    private static string CpuName()
    {
        try
        {
            return (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "").Trim();
        }
        catch { return ""; }
    }
}
