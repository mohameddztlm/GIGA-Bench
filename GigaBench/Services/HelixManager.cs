using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GigaBench.Services;

/// <summary>
/// Gets HelixSR ready: downloads the official release from GitHub (unchanged), extracts it,
/// and runs HelixSR's own setup in a visible window so the user agrees to NVIDIA's download there.
/// GIGA Bench never ships or shares HelixSR or the network it builds.
/// </summary>
public sealed class HelixManager : INotifyPropertyChanged
{
    public sealed record Release(string Version, string AssetName, string Url, long Size);

    private const string Repo = "lonewolf0622/HelixSR";
    private const long BuiltMinSize = 20L * 1024 * 1024;   // an unbuilt helixsr.dll is much smaller

    public static HelixManager Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private static readonly HttpClient Http = CreateClient();

    public string Folder { get; private set; } = "";
    public string Version { get; private set; } = "";
    public bool IsBuilt { get; private set; }
    public bool HasPresetK { get; private set; }
    public bool IsBusy { get; private set; }
    public bool IsSetupRunning { get; private set; }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GIGA-Bench/" + App.Version);
        return client;
    }

    // ---------------- State ----------------

    /// <summary>Finds the HelixSR folder to use and whether its network is built.</summary>
    public void Refresh()
    {
        var s = SettingsService.Instance.Current;
        string? dir = null;

        if (!string.IsNullOrEmpty(s.HelixFolder) && LooksLikeHelix(s.HelixFolder))
        {
            dir = s.HelixFolder;
        }
        else if (Directory.Exists(s.ToolsFolder))
        {
            dir = Directory.EnumerateDirectories(s.ToolsFolder, "HelixSR-*")
                .Where(LooksLikeHelix)
                .OrderByDescending(d => ParseVersion(VersionFromName(Path.GetFileName(d))))
                .FirstOrDefault();
        }

        Folder = dir ?? "";
        Version = dir == null ? "" : VersionFromName(Path.GetFileName(dir));
        IsBuilt = dir != null && IsBuiltIn(dir);
        HasPresetK = dir != null && PresetKBuiltIn(dir);
        RaiseAll();
    }

    public static bool LooksLikeHelix(string dir) =>
        File.Exists(Path.Combine(dir, "helixsr-setup.ps1")) || File.Exists(Path.Combine(dir, "helixsr-setup.bat"));

    public static bool IsBuiltIn(string dir)
    {
        var dll = Path.Combine(dir, "HelixSR", "helixsr.dll");
        try { return File.Exists(dll) && new FileInfo(dll).Length >= BuiltMinSize; }
        catch { return false; }
    }

    private static bool PresetKBuiltIn(string dir)
    {
        var k = Path.Combine(dir, "HelixSR", "k");
        try
        {
            return Directory.Exists(k) &&
                   Directory.EnumerateFiles(k, "*.dll").Any(f => new FileInfo(f).Length >= BuiltMinSize);
        }
        catch { return false; }
    }

    private static string VersionFromName(string name)
    {
        var m = Regex.Match(name, @"(\d+(\.\d+)+)");
        return m.Success ? m.Groups[1].Value : "";
    }

    private static System.Version ParseVersion(string v) =>
        System.Version.TryParse(v, out var parsed) ? parsed : new System.Version(0, 0);

    // ---------------- Use a folder the user already has ----------------

    public bool UseExisting(string dir)
    {
        var loc = Loc.Instance;
        if (!LooksLikeHelix(dir))
        {
            StatusService.Instance.Error(loc["Helix_InvalidFolder"]);
            return false;
        }
        SettingsService.Instance.Current.HelixFolder = dir;
        SettingsService.Instance.Save();
        Refresh();
        StatusService.Instance.Success(loc.Format("Helix_UsingFolder", dir));
        if (!IsBuilt) StatusService.Instance.Warning(loc["Helix_ExistingNotBuilt"]);
        return true;
    }

    // ---------------- Download ----------------

    public async Task<Release?> GetLatestAsync()
    {
        var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        using var doc = JsonDocument.Parse(json);
        foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            var name = asset.GetProperty("name").GetString() ?? "";
            if (!Regex.IsMatch(name, @"^HelixSR-[0-9.]+\.zip$")) continue;
            return new Release(
                VersionFromName(name),
                name,
                asset.GetProperty("browser_download_url").GetString() ?? "",
                asset.GetProperty("size").GetInt64());
        }
        return null;
    }

    /// <summary>Downloads and extracts the latest official HelixSR release into the tools folder.</summary>
    public async Task<bool> DownloadLatestAsync()
    {
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        var settings = SettingsService.Instance;
        SetBusy(true);
        status.SetBusy(true);

        try
        {
            status.Info(loc["Helix_Checking"]);
            var release = await GetLatestAsync();
            if (release == null)
            {
                status.Error(loc["Helix_NoRelease"]);
                return false;
            }
            status.Info(loc.Format("Helix_Latest", release.Version));

            var tools = settings.Current.ToolsFolder;
            Directory.CreateDirectory(tools);
            var target = Path.Combine(tools, "HelixSR-" + release.Version);

            if (!LooksLikeHelix(target))
            {
                var zip = Path.Combine(tools, release.AssetName);
                if (!File.Exists(zip) || new FileInfo(zip).Length != release.Size)
                    await DownloadFileAsync(release, zip);

                status.Info(loc["Helix_Extracting"]);
                status.SetBusy(true);
                await Task.Run(() => Extract(zip, tools, target));
                status.Success(loc.Format("Helix_Extracted", release.Version));
            }
            else
            {
                status.Info(loc.Format("Helix_AlreadyHave", release.Version));
            }

            settings.Current.HelixFolder = "";   // use the newest folder in the tools folder
            settings.Save();
            Refresh();
            return Folder != "";
        }
        catch (Exception ex)
        {
            status.Error(loc.Format("Helix_DownloadFailed", ex.Message));
            return false;
        }
        finally
        {
            status.SetBusy(false);
            SetBusy(false);
        }
    }

    private static async Task DownloadFileAsync(Release release, string zip)
    {
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        var part = zip + ".part";

        using (var response = await Http.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            long total = response.Content.Headers.ContentLength ?? release.Size;

            await using var input = await response.Content.ReadAsStreamAsync();
            await using var output = File.Create(part);
            var buffer = new byte[1 << 16];
            long done = 0;
            int read;
            var lastUpdate = DateTime.MinValue;

            status.Info(loc.Format("Helix_Downloading", release.AssetName, 0));
            while ((read = await input.ReadAsync(buffer)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read));
                done += read;
                if ((DateTime.Now - lastUpdate).TotalMilliseconds > 300)
                {
                    lastUpdate = DateTime.Now;
                    double pct = total > 0 ? done * 100.0 / total : 0;
                    status.SetBusy(true, pct);
                    status.Update(loc.Format("Helix_Downloading", release.AssetName, (int)pct));
                }
            }
        }

        File.Move(part, zip, true);
        status.Success(loc["Helix_Downloaded"]);
    }

    private static void Extract(string zip, string tools, string target)
    {
        var temp = Path.Combine(tools, "_extract_" + Guid.NewGuid().ToString("N")[..8]);
        ZipFile.ExtractToDirectory(zip, temp, true);

        // The zip may hold the files directly or inside one folder
        var source = LooksLikeHelix(temp)
            ? temp
            : Directory.EnumerateDirectories(temp).FirstOrDefault(LooksLikeHelix) ?? temp;

        if (Directory.Exists(target)) Directory.Delete(target, true);
        Directory.Move(source, target);
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
    }

    // ---------------- Build (HelixSR's own setup, answered from GIGA Bench) ----------------

    public const string NvidiaLicenseUrl = "https://github.com/NVIDIA/DLSS/blob/v310.7.0/LICENSE.txt";

    /// <summary>A question from HelixSR's setup that GIGA Bench does not know: shown to the user as a card.</summary>
    public string PendingQuestion { get; private set; } = "";
    public string PendingContext { get; private set; } = "";
    private TaskCompletionSource<bool>? _answer;

    public void AnswerQuestion(bool yes) => _answer?.TrySetResult(yes);

    /// <summary>
    /// Runs HelixSR's own setup hidden, reads what it prints and answers its questions:
    /// Preset K with the user's choice, NVIDIA's download with the consent the user gave in GIGA Bench,
    /// any other question by asking the user, and the game list with Enter (GIGA Bench installs games itself).
    /// Everything the setup prints is kept in logs\helixsr_setup_*.log.
    /// </summary>
    public async Task<bool> RunSetupAsync(bool wantPresetK, bool nvidiaConsent)
    {
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        if (Folder == "") return false;

        var ps1 = Path.Combine(Folder, "helixsr-setup.ps1");
        if (!File.Exists(ps1))
        {
            status.Error(loc["Helix_InvalidFolder"]);
            return false;
        }

        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{ps1}\"")
        {
            WorkingDirectory = Folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        psi.Environment["PYTHONUNBUFFERED"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.Environment["NO_COLOR"] = "1";

        var logFile = Path.Combine(StatusService.Instance.LogFolder, $"helixsr_setup_{DateTime.Now:yyyy-MM-dd_HH-mm}.log");
        var log = TextWriter.Synchronized(new StreamWriter(logFile, append: true) { AutoFlush = true });

        Process process;
        try
        {
            process = Process.Start(psi) ?? throw new InvalidOperationException("powershell did not start");
        }
        catch (Exception ex)
        {
            log.Dispose();
            status.Error(loc.Format("Status_Error", ex.Message));
            return false;
        }

        IsSetupRunning = true;
        RaiseAll();
        status.SetBusy(true);
        status.Info(loc["Setup_Started"]);
        process.StandardInput.AutoFlush = true;

        var recent = new Queue<string>();
        bool presetKAnswered = false;
        var lastOutput = DateTime.Now;
        var lastLine = "";
        var stdinLock = new SemaphoreSlim(1, 1);

        async Task Send(string text)
        {
            await stdinLock.WaitAsync();
            try { await process.StandardInput.WriteLineAsync(text); log.WriteLine("> " + text); }
            catch { }
            finally { stdinLock.Release(); }
        }

        void HandleLine(string raw)
        {
            var line = StripAnsi(raw).TrimEnd();
            if (line.Length == 0) return;
            log.WriteLine(line);
            lastLine = line;
            recent.Enqueue(line);
            while (recent.Count > 8) recent.Dequeue();

            var m = ProgressLine.Match(line);
            if (m.Success)
            {
                status.SetBusy(true, double.Parse(m.Groups[1].Value));
                status.Update(loc.Format("Setup_Progress", m.Groups[1].Value, m.Groups[2].Value.Trim()));
                return;
            }
            if (line.Contains("error", StringComparison.OrdinalIgnoreCase) && line.StartsWith("[helixsr-setup]"))
                status.Error("HelixSR: " + line.Replace("[helixsr-setup]", "").Trim());
            else if (line.StartsWith("[helixsr-setup]") && !line.Contains("compile "))
                status.Info("HelixSR: " + line.Replace("[helixsr-setup]", "").Trim());
        }

        async Task HandlePrompt(string prompt)
        {
            var q = prompt.Trim().TrimEnd(':').Trim();
            var context = string.Join("\n", recent);

            if (q.Contains("Enter when done", StringComparison.OrdinalIgnoreCase))
            {
                // HelixSR's game list: GIGA Bench installs games itself, so finish here
                status.Info(loc["Setup_SkipGames"]);
                await Send("");
                try { process.StandardInput.Close(); } catch { }
                return;
            }
            if (q.Contains("Preset K", StringComparison.OrdinalIgnoreCase))
            {
                presetKAnswered = true;
                status.Info(loc[wantPresetK ? "Setup_PresetK_Yes" : "Setup_PresetK_No"]);
                await Send(wantPresetK ? "y" : "n");
                return;
            }
            if (q.StartsWith("Download it now", StringComparison.OrdinalIgnoreCase) &&
                context.Contains("nvngx_dlss", StringComparison.OrdinalIgnoreCase))
            {
                status.Info(loc[nvidiaConsent ? "Setup_Nvidia_Yes" : "Setup_Nvidia_No"]);
                await Send(nvidiaConsent ? "y" : "n");
                return;
            }

            // A question GIGA Bench does not know (e.g. from a newer HelixSR): ask the user
            _answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            PendingQuestion = q;
            PendingContext = context;
            RaiseAll();
            status.Warning(loc["Setup_Question"]);
            bool yes = await _answer.Task;
            PendingQuestion = "";
            PendingContext = "";
            RaiseAll();
            await Send(yes ? "y" : "n");
        }

        // Errors go to the log only
        var errTask = Task.Run(async () =>
        {
            string? l;
            while ((l = await process.StandardError.ReadLineAsync()) != null)
            {
                log.WriteLine("! " + l);
                if (l.Trim().Length > 0) status.Warning("HelixSR: " + StripAnsi(l).Trim());
            }
        });

        // Safety net: if the Preset K question is not seen as a prompt, answer it after a quiet moment
        var watchdog = Task.Run(async () =>
        {
            while (!process.HasExited)
            {
                await Task.Delay(1000);
                if (!presetKAnswered && lastLine.Contains("Preset K is optional") &&
                    (DateTime.Now - lastOutput).TotalSeconds > 4)
                {
                    presetKAnswered = true;
                    await Send(wantPresetK ? "y" : "n");
                }
            }
        });

        try
        {
            var reader = process.StandardOutput;
            var buffer = new char[4096];
            var pending = new System.Text.StringBuilder();
            int read;
            while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                lastOutput = DateTime.Now;
                for (int i = 0; i < read; i++)
                {
                    char c = buffer[i];
                    if (c == '\r') continue;
                    if (c == '\n')
                    {
                        HandleLine(pending.ToString());
                        pending.Clear();
                    }
                    else pending.Append(c);
                }

                // A question is printed without a line end
                var tail = StripAnsi(pending.ToString()).TrimEnd();
                var bare = tail.TrimEnd(':').TrimEnd();
                if (bare.EndsWith("[y/N]", StringComparison.OrdinalIgnoreCase) ||
                    bare.EndsWith("[Y/n]", StringComparison.OrdinalIgnoreCase) ||
                    tail.Contains("Enter when done", StringComparison.OrdinalIgnoreCase))
                {
                    log.WriteLine(tail);
                    pending.Clear();
                    await HandlePrompt(tail);
                }
            }
            await process.WaitForExitAsync();
            await errTask;
        }
        catch (Exception ex)
        {
            status.Error(loc.Format("Status_Error", ex.Message));
        }
        finally
        {
            log.WriteLine($"exit code {(process.HasExited ? process.ExitCode : -1)}");
            log.Dispose();
            IsSetupRunning = false;
            PendingQuestion = "";
            status.SetBusy(false);
            Refresh();
        }

        if (IsBuilt)
        {
            status.Success(loc.Format("Helix_Ready", Version));
            return true;
        }
        status.Error(loc["Helix_NotBuilt"]);
        return false;
    }

    private static readonly Regex ProgressLine = new(@"\]\s+(\d{1,3})%\s+\d+:\d\d\s+(.*)$");
    private static readonly Regex Ansi = new(@"\x1B\[[0-9;]*[A-Za-z]");
    private static string StripAnsi(string s) => Ansi.Replace(s, "");

    // ---------------- Helpers ----------------

    private void SetBusy(bool busy)
    {
        IsBusy = busy;
        RaiseAll();
    }

    private void RaiseAll()
    {
        void Run()
        {
            foreach (var name in new[] { nameof(Folder), nameof(Version), nameof(IsBuilt), nameof(HasPresetK), nameof(IsBusy), nameof(IsSetupRunning), nameof(PendingQuestion) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        var d = System.Windows.Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) Run();
        else d.BeginInvoke(new Action(Run));
    }
}
