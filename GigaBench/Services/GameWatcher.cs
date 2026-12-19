using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>
/// Watches for a game with HelixSR (installed by GIGA Bench) to start, reads HelixSR's log while it runs,
/// and shows in the game (RTSS overlay) whether HelixSR is really working, with the model, quality and resolution.
/// If it is not working yet, the text tells the player to turn on an upscaler in the game.
/// </summary>
public static class GameWatcher
{
    private static CancellationTokenSource? _cts;
    private static string _lastText = "";
    private static string _runningGame = "";

    public static void Start()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try { Tick(); } catch { }
                try { await Task.Delay(1000, token); } catch { }
            }
        }, token);
    }

    public static void Stop()
    {
        _cts?.Cancel();
        _cts = null;
        RtssOsd.Release();
    }

    private static void Tick()
    {
        var settings = SettingsService.Instance.Current;
        var (game, process) = FindRunningGame();

        if (game == null || process == null)
        {
            if (_runningGame != "")
            {
                StatusService.Instance.Info(Loc.Instance.Format("Osd_GameClosed", _runningGame));
                _runningGame = "";
            }
            Clear();
            return;
        }

        if (_runningGame != game.Name)
        {
            _runningGame = game.Name;
            StatusService.Instance.Info(Loc.Instance.Format("Osd_GameStarted", game.Name));
            if (settings.ShowOverlay && RtssOsd.GetState() == RtssOsd.State.InstalledNotRunning && RtssOsd.StartRtss())
                StatusService.Instance.Info(Loc.Instance["Osd_RtssStarted"]);
        }

        if (!settings.ShowOverlay)
        {
            Clear();
            return;
        }

        var text = BuildText(game, process, settings.OverlayPlacement);
        if (text != _lastText)
        {
            if (RtssOsd.Update(text)) _lastText = text;
        }
    }

    private static void Clear()
    {
        if (_lastText == "") return;
        RtssOsd.Release();
        _lastText = "";
    }

    private static (GameInfo? game, Process? process) FindRunningGame()
    {
        var games = GameLibrary.Instance.Games.ToList().Where(HelixInstaller.IsInstalledByUs).ToList();
        if (games.Count == 0) return (null, null);

        foreach (var g in games)
        {
            var name = Path.GetFileNameWithoutExtension(g.ExePath);
            if (name == "") continue;
            var procs = Process.GetProcessesByName(name);
            if (procs.Length > 0) return (g, procs[0]);
        }
        return (null, null);
    }

    // ---------------- What HelixSR is doing ----------------

    private static readonly Regex RenderLine = new(@"render (\d{3,4})x(\d{3,4}) -> (\d{3,4})x(\d{3,4})", RegexOptions.IgnoreCase);
    private static readonly Regex VersionLine = new(@"HelixSR[^0-9\r\n]{0,12}v?(\d+\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);

    private static readonly Regex CreatedLine = new(@"feature \d+ created", RegexOptions.IgnoreCase);
    private static readonly Regex DispatchLine = new(@"dispatch \d+: render (\d{3,4})x(\d{3,4}) -> (\d{3,4})x(\d{3,4})", RegexOptions.IgnoreCase);
    private static readonly Regex InputLine = new(@"input: (\w+) -> NGX", RegexOptions.IgnoreCase);

    /// <summary>
    /// What HelixSR's log says right now (the log starts fresh each time the game starts):
    /// "created" / "eval" / "dispatch" lines while the upscaler runs (a dispatch line every 600 frames),
    /// "destroy after N frames" when the game turns its upscaler off, "input: FSR -> NGX" for the game option in use,
    /// and "model-e:" / "model-k:" for the network that really runs.
    /// </summary>
    private static string BuildText(GameInfo g, Process process, string position)
    {
        var body = BuildBody(g, process);

        // Settings changed in GIGA Bench after the game started: the game reads them only when it starts
        DateTime started;
        try { started = process.StartTime; } catch { started = DateTime.MaxValue; }
        if (GameSettings.LastChange(g.ExeDir) > started)
            body += "\n<C=FFB020>GIGA settings changed: restart the game to apply them<C>";

        int lines = body.Split('\n').Length;
        return PositionTag(position, process, lines) + body;
    }

    private static string BuildBody(GameInfo g, Process process)
    {
        const string prefix = "";
        const string green = "3DDC84", red = "FF5A5F", orange = "FFB020", grey = "C8C8D2";
        var log = FindLog(g);
        DateTime started;
        try { started = process.StartTime; } catch { started = DateTime.Now.AddMinutes(-1); }

        string tail = "";
        try
        {
            if (log != "" && File.Exists(log) && File.GetLastWriteTime(log) >= started.AddSeconds(-2))
                tail = Tail(log);
        }
        catch { }

        // The game can keep several upscalers at once (e.g. a full-resolution one for some passes) and recreates
        // them when settings change; HelixSR logs one "created" and one "destroy after" for each. Upscalers still
        // alive = created - destroyed: 0 means the game's upscaler is off.
        int created = CreatedLine.Matches(tail).Count;
        int destroyed = Regex.Matches(tail, "destroy after").Count;

        if (created == 0)
        {
            // HelixSR has not started an upscaler in this session yet
            return $"{prefix}<C={orange}>GIGA Bench | HelixSR ready, waiting for the game<C>\n" +
                   $"<C={grey}>Turn on DLSS / FSR / XeSS in the game's graphics settings<C>";
        }

        if (created - destroyed <= 0)
        {
            return $"{prefix}<C={red}>GIGA Bench | HelixSR OFF<C>\n" +
                   $"<C={grey}>Now: the game's own picture (upscaler turned off in the game)<C>\n" +
                   $"<C={grey}>Turn on DLSS / FSR / XeSS to use HelixSR again<C>";
        }

        var version = VersionLine.Matches(tail).LastOrDefault()?.Groups[1].Value ?? HelixManager.Instance.Version;
        int lastE = tail.LastIndexOf("model-e:", StringComparison.OrdinalIgnoreCase);
        int lastK = tail.LastIndexOf("model-k:", StringComparison.OrdinalIgnoreCase);
        string model = lastK > lastE ? "DLSS 4 Transformer (Preset K)"
                     : lastE >= 0 ? "DLSS 3.7 CNN (Model E)"
                     : GameSettings.Read(g).Model == "K" ? "DLSS 4 Transformer (Preset K)" : "DLSS 3.7 CNN (Model E)";

        string resText = "";
        // The main upscaler is the one with "dispatch" lines; else the last one seen
        var r = DispatchLine.Matches(tail).LastOrDefault() ?? RenderLine.Matches(tail).LastOrDefault();
        if (r != null)
        {
            double renderH = double.Parse(r.Groups[2].Value), outH = double.Parse(r.Groups[4].Value);
            double k = outH / Math.Max(1, renderH);
            string mode = k < 1.1 ? "DLAA" : k < 1.6 ? "Quality" : k < 1.85 ? "Balanced" : k < 2.5 ? "Performance" : "Ultra Performance";
            resText = $" | {mode} {renderH:0}p -> {outH:0}p";
        }

        var input = InputLine.Matches(tail).LastOrDefault()?.Groups[1].Value.ToUpperInvariant() ?? "";
        string inputText = input switch
        {
            "" => "",
            "DLSS" => "\nGame option: DLSS (runs HelixSR)",
            _ => $"\nGame option: {input} (replaced by HelixSR)",
        };

        return $"{prefix}<C={green}>GIGA Bench | HelixSR {version} ON<C>\n" +
               $"<C={grey}>{model}{resText}{inputText}<C>";
    }

    private static readonly Dictionary<string, (string path, DateTime found)> LogCache = new();

    /// <summary>HelixSR\helixsr.log next to its DLL; else the newest helixsr.log near the game exe.</summary>
    private static string FindLog(GameInfo g)
    {
        var standard = Path.Combine(g.ExeDir, "HelixSR", "helixsr.log");
        if (File.Exists(standard)) return standard;
        if (LogCache.TryGetValue(g.ExeDir, out var c) && (DateTime.Now - c.found).TotalSeconds < 10) return c.path;
        var found = "";
        try
        {
            var opts = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true };
            found = Directory.EnumerateFiles(g.ExeDir, "helixsr.log", opts)
                .OrderByDescending(File.GetLastWriteTime).FirstOrDefault() ?? "";
        }
        catch { }
        LogCache[g.ExeDir] = (found, DateTime.Now);
        return found;
    }

    /// <summary>
    /// RTSS position tag in the game's own pixels: the size of the game window (games can run at another
    /// resolution than the desktop), else the screen. Bottom positions leave room for the number of lines.
    /// </summary>
    private static string PositionTag(string position, Process process, int lines)
    {
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1);   // SM_CXSCREEN, SM_CYSCREEN
        try
        {
            process.Refresh();
            var hwnd = process.MainWindowHandle;
            if (hwnd != IntPtr.Zero && GetClientRect(hwnd, out var rc) && rc.Right > 320 && rc.Bottom > 240)
            {
                w = rc.Right;
                h = rc.Bottom;
            }
        }
        catch { }

        int textHeight = lines * 24 + 24;
        // No position tag = RTSS puts our text right under the other programs' text (MSI Afterburner),
        // the way GIGA Bench's first version did
        return position == "topleft" ? "<P=12,12>" : "";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);

    private static string Tail(string file, int bytes = 4 * 1024 * 1024)
    {
        using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long start = Math.Max(0, fs.Length - bytes);
        fs.Seek(start, SeekOrigin.Begin);
        var buffer = new byte[fs.Length - start];
        int read = fs.Read(buffer, 0, buffer.Length);
        return Encoding.ASCII.GetString(buffer, 0, read);
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
