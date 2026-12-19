using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>
/// Puts HelixSR into a game the way HelixSR's README describes for a manual install, and takes it out again:
/// HelixSR Scaler (OptiScaler) as dxgi.dll / winmm.dll / version.dll, OptiScaler.ini, the OptiScaler folder
/// and the HelixSR folder, next to the game's exe. Every game file that would be replaced is moved to
/// GIGA_backup first, and GIGA_HelixSR_installed.txt lists what was added, so removal puts the game back as it was.
/// </summary>
public static class HelixInstaller
{
    public const string MarkerFile = "GIGA_HelixSR_installed.txt";
    public const string BackupFolder = "GIGA_backup";

    private static readonly string[] ProxyNames = { "dxgi.dll", "winmm.dll", "version.dll", "dbghelp.dll", "winhttp.dll", "wininet.dll" };

    public enum CheckKind { Ok, Info, Warning, Error }

    public sealed record CheckLine(CheckKind Kind, string Text);

    public sealed class CheckResult
    {
        public List<CheckLine> Lines { get; } = new();
        public bool CanInstall { get; set; } = true;
        public bool NeedsAdmin { get; set; }
        public bool HasAntiCheat { get; set; }
    }

    public static bool IsAdmin()
    {
        try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { return false; }
    }

    public static bool IsInstalledByUs(GameInfo g) =>
        !string.IsNullOrEmpty(g.ExeDir) && File.Exists(Path.Combine(g.ExeDir, MarkerFile));

    // ---------------- Checks ----------------

    public static CheckResult Check(GameInfo g)
    {
        var loc = Loc.Instance;
        var r = new CheckResult();
        void Add(CheckKind kind, string text, bool blocks = false)
        {
            r.Lines.Add(new CheckLine(kind, text));
            if (blocks) r.CanInstall = false;
        }

        var helix = HelixManager.Instance;
        if (helix.IsBuilt) Add(CheckKind.Ok, loc.Format("Check_HelixReady", helix.Version));
        else Add(CheckKind.Error, loc["Check_HelixNotReady"], blocks: true);

        if (g.ExePath == "" || !Directory.Exists(g.ExeDir))
            Add(CheckKind.Error, loc["Check_NoExe"], blocks: true);
        else
            Add(CheckKind.Ok, loc.Format("Check_ExeDir", g.ExeDir));

        if (g.NoUpscaler) Add(CheckKind.Error, loc["Check_NoUpscaler"], blocks: true);
        else Add(CheckKind.Ok, loc["Check_Upscaler"]);

        if (IsGameRunning(g)) Add(CheckKind.Error, loc["Check_Running"], blocks: true);
        else Add(CheckKind.Ok, loc["Check_Closed"]);

        if (Directory.Exists(g.ExeDir))
        {
            switch (CanWrite(g.ExeDir))
            {
                case WriteResult.Ok:
                    Add(CheckKind.Ok, loc["Check_Writable"]);
                    break;
                case WriteResult.NeedsAdmin:
                    r.NeedsAdmin = true;
                    Add(CheckKind.Error, loc["Check_NeedsAdmin"], blocks: true);
                    break;
                default:
                    Add(CheckKind.Error, loc["Check_ReadOnly"], blocks: true);
                    break;
            }
        }

        // HelixSR (or OptiScaler) put there by another tool: installing on top would mix files
        if (!IsInstalledByUs(g) && g.HelixInstalled)
            Add(CheckKind.Error, loc["Check_OtherInstall"], blocks: true);

        if (g.HasAntiCheat)
        {
            r.HasAntiCheat = true;
            Add(CheckKind.Warning, loc.Format("Check_AntiCheat", g.AntiCheatName));
        }

        return r;
    }

    public static bool IsGameRunning(GameInfo g)
    {
        var exeName = Path.GetFileNameWithoutExtension(g.ExePath);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (exeName != "" && p.ProcessName.Equals(exeName, StringComparison.OrdinalIgnoreCase)) return true;
                var file = p.MainModule?.FileName;
                if (file != null && file.StartsWith(g.InstallDir, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            finally { p.Dispose(); }
        }
        return false;
    }

    private enum WriteResult { Ok, NeedsAdmin, ReadOnly }

    private static WriteResult CanWrite(string dir)
    {
        var test = Path.Combine(dir, "giga_write_test.tmp");
        try
        {
            File.WriteAllText(test, "x");
            File.Delete(test);
            return WriteResult.Ok;
        }
        catch (UnauthorizedAccessException)
        {
            return IsAdmin() ? WriteResult.ReadOnly : WriteResult.NeedsAdmin;
        }
        catch
        {
            return WriteResult.ReadOnly;
        }
    }

    // ---------------- Install ----------------

    public static void Install(GameInfo g)
    {
        var loc = Loc.Instance;
        var status = StatusService.Instance;
        var helixDir = HelixManager.Instance.Folder;
        var scaler = Path.Combine(helixDir, "helixsr-scaler");
        var game = g.ExeDir;

        var proxy = ProxyNames.FirstOrDefault(n => !File.Exists(Path.Combine(game, n))) ?? "dxgi.dll";
        var items = new (string source, string target)[]
        {
            (Path.Combine(scaler, "OptiScaler.dll"), proxy),
            (Path.Combine(scaler, "OptiScaler.ini"), "OptiScaler.ini"),
            (Path.Combine(scaler, "OptiScaler"), "OptiScaler"),
            (Path.Combine(helixDir, "HelixSR"), "HelixSR"),
        };

        foreach (var (source, _) in items)
            if (!File.Exists(source) && !Directory.Exists(source))
                throw new FileNotFoundException(loc.Format("Install_MissingFile", source));

        // The marker is written first, so a failure halfway can still be undone by Remove
        var added = items.Select(i => i.target).Append("OptiScaler.log").ToList();
        added.Add("#helixsr=" + HelixManager.Instance.Version);   // lines starting with # are notes, not files
        File.WriteAllLines(Path.Combine(game, MarkerFile), added);

        try
        {
            var backup = Path.Combine(game, BackupFolder);
            foreach (var (source, target) in items)
            {
                var dest = Path.Combine(game, target);
                if (File.Exists(dest) || Directory.Exists(dest))
                {
                    Directory.CreateDirectory(backup);
                    MoveAny(dest, Path.Combine(backup, target));
                    status.Info(loc.Format("Install_BackedUp", target));
                }
                status.Info(loc.Format("Install_Copying", target));
                CopyAny(source, dest);
            }
        }
        catch
        {
            try { Remove(g); } catch { }
            throw;
        }

        status.Success(loc.Format("Install_ProxyName", proxy));
        g.HelixInstalled = true;
        g.NotifyChanged();
        GameLibrary.Instance.SaveCache();
    }

    /// <summary>The HelixSR version GIGA Bench put in this game ("" for installs older than this note).</summary>
    public static string InstalledVersion(GameInfo g)
    {
        try
        {
            var marker = Path.Combine(g.ExeDir, MarkerFile);
            if (!File.Exists(marker)) return "";
            var line = File.ReadAllLines(marker).FirstOrDefault(l => l.StartsWith("#helixsr="));
            return line?["#helixsr=".Length..].Trim() ?? "";
        }
        catch { return ""; }
    }

    /// <summary>Puts the HelixSR from the tools folder into the game again, keeping the game's picture settings.</summary>
    public static void Update(GameInfo g)
    {
        var settings = GameSettings.Read(g);
        Remove(g);
        Install(g);
        try
        {
            GameSettings.SetModel(g, settings.Model);
            GameSettings.SetRatio(g, settings.Ratio);
            GameSettings.SetSharpness(g, settings.SharpnessOn, settings.Sharpness);
            GameSettings.SetDeepReuse(g, settings.DeepReuse);
            GameSettings.SetInt8(g, settings.Int8);
            GameSettings.SetReflex(g, settings.Reflex);
            GameSettings.SetNetworkResolution(g, settings.NetworkResolution);
        }
        catch { }   // a setting the new version does not have stays at its default
    }

    // ---------------- Remove ----------------

    public static void Remove(GameInfo g)
    {
        var loc = Loc.Instance;
        var game = g.ExeDir;
        var marker = Path.Combine(game, MarkerFile);
        if (!File.Exists(marker)) throw new InvalidOperationException(loc["Remove_NotOurs"]);

        foreach (var line in File.ReadAllLines(marker))
        {
            var name = line.Trim();
            if (name == "" || name.StartsWith("#") || name.Contains("..")) continue;
            foreach (var path in new[] { Path.Combine(game, name), Path.Combine(game, name + ".off") })
                DeleteAny(path);
        }

        var backup = Path.Combine(game, BackupFolder);
        if (Directory.Exists(backup))
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(backup))
                MoveAny(entry, Path.Combine(game, Path.GetFileName(entry)));
            Directory.Delete(backup, true);
        }
        File.Delete(marker);

        g.HelixInstalled = false;
        g.NotifyChanged();
        GameLibrary.Instance.SaveCache();
    }

    // ---------------- File helpers ----------------

    private static void CopyAny(string source, string dest)
    {
        if (File.Exists(source))
        {
            File.Copy(source, dest, true);
            return;
        }
        Directory.CreateDirectory(dest);
        foreach (var dir in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(dest, Path.GetRelativePath(source, dir)));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(dest, Path.GetRelativePath(source, file)), true);
    }

    private static void MoveAny(string source, string dest)
    {
        DeleteAny(dest);
        if (File.Exists(source)) File.Move(source, dest);
        else if (Directory.Exists(source)) Directory.Move(source, dest);
    }

    private static void DeleteAny(string path)
    {
        if (File.Exists(path)) File.Delete(path);
        else if (Directory.Exists(path)) Directory.Delete(path, true);
    }

    /// <summary>Starts GIGA Bench again with administrator rights (for games in Program Files).</summary>
    public static bool RestartAsAdmin()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe == null) return false;
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
            System.Windows.Application.Current.Shutdown();
            return true;
        }
        catch
        {
            return false;   // the user said no to the Windows prompt
        }
    }
}
