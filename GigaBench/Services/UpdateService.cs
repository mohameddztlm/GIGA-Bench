using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GigaBench.Services;

/// <summary>
/// Checks GitHub for new versions of GIGA Bench and HelixSR, updates GIGA Bench itself
/// (download, close, replace the exe, start again) and tells the user (tray notification, sidebar badge, status bar).
/// </summary>
public sealed class UpdateService : INotifyPropertyChanged
{
    public const string GigaRepo = "mohameddztlm/GIGA-Bench";

    public static UpdateService Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private static readonly HttpClient Http = CreateClient();

    public bool IsChecking { get; private set; }
    public DateTime LastCheck { get; private set; }

    public string GigaLatest { get; private set; } = "";
    public string GigaNotes { get; private set; } = "";
    public string GigaAssetUrl { get; private set; } = "";
    public bool GigaUpdate => GigaLatest != "" && Newer(GigaLatest, App.Version);

    public string HelixLatest { get; private set; } = "";
    public string HelixNotes { get; private set; } = "";
    public bool HelixUpdate => HelixLatest != "" && Newer(HelixLatest, HelixManager.Instance.Version);

    /// <summary>Games with HelixSR from GIGA Bench whose HelixSR is older than the one in the tools folder.</summary>
    public List<Models.GameInfo> OutdatedGames =>
        GameLibrary.Instance.Games.ToList().Where(g => HelixInstaller.IsInstalledByUs(g) &&
            HelixManager.Instance.IsBuilt && HelixInstaller.InstalledVersion(g) != HelixManager.Instance.Version).ToList();

    public int Count => (GigaUpdate ? 1 : 0) + (HelixUpdate ? 1 : 0) + (OutdatedGames.Count > 0 ? 1 : 0);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GIGA-Bench/" + App.Version);
        return client;
    }

    public static bool Newer(string latest, string current) =>
        Version.TryParse(Clean(latest), out var a) && (!Version.TryParse(Clean(current), out var b) || a > b);

    private static string Clean(string v)
    {
        var m = Regex.Match(v ?? "", @"\d+(\.\d+)+");
        return m.Success ? m.Value : "";
    }

    // ---------------- Check ----------------

    public async Task CheckAsync(bool notify)
    {
        if (IsChecking) return;
        IsChecking = true;
        Raise();
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        status.Info(loc["Upd_Checking"]);

        int before = Count;
        try
        {
            await CheckGigaAsync();
            await CheckHelixAsync();
            LastCheck = DateTime.Now;
            SettingsService.Instance.Current.LastUpdateCheck = LastCheck;
            SettingsService.Instance.Save();

            if (Count == 0) status.Success(loc["Upd_NoneFound"]);
            else
            {
                status.Warning(loc.Format("Upd_Found", Count));
                if (notify && Count > before) TrayService.Notify(loc["Upd_NotifyTitle"], NotifyText());
            }
        }
        catch (Exception ex)
        {
            status.Warning(loc.Format("Upd_Failed", ex.Message));
        }
        finally
        {
            IsChecking = false;
            Raise();
        }
    }

    private string NotifyText()
    {
        var loc = Loc.Instance;
        var parts = new List<string>();
        if (GigaUpdate) parts.Add(loc.Format("Upd_NotifyGiga", GigaLatest));
        if (HelixUpdate) parts.Add(loc.Format("Upd_NotifyHelix", HelixLatest));
        if (OutdatedGames.Count > 0) parts.Add(loc.Format("Upd_NotifyGames", OutdatedGames.Count));
        return string.Join("\n", parts);
    }

    private async Task CheckGigaAsync()
    {
        // The list, not /releases/latest: "latest" skips pre-releases (betas)
        using var response = await Http.GetAsync($"https://api.github.com/repos/{GigaRepo}/releases?per_page=10");
        if (!response.IsSuccessStatusCode) return;   // no release yet

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement.EnumerateArray()
            .Where(r => !(r.TryGetProperty("draft", out var d) && d.GetBoolean()))
            .OrderByDescending(r => System.Version.TryParse(Clean(r.GetProperty("tag_name").GetString() ?? ""), out var v) ? v : new System.Version(0, 0))
            .FirstOrDefault();
        if (root.ValueKind != JsonValueKind.Object) return;
        GigaLatest = Clean(root.GetProperty("tag_name").GetString() ?? "");
        GigaNotes = Trim(root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "");
        GigaAssetUrl = "";
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            var name = asset.GetProperty("name").GetString() ?? "";
            if (name.Equals("GIGA_Bench.exe", StringComparison.OrdinalIgnoreCase))
                GigaAssetUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
        }
    }

    private async Task CheckHelixAsync()
    {
        var json = await Http.GetStringAsync("https://api.github.com/repos/lonewolf0622/HelixSR/releases/latest");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        HelixNotes = Trim(root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "");
        var release = await HelixManager.Instance.GetLatestAsync();
        HelixLatest = release?.Version ?? "";
    }

    private static string Trim(string notes)
    {
        notes = notes.Replace("\r", "").Trim();
        return notes.Length > 1500 ? notes[..1500] + "\n..." : notes;
    }

    // ---------------- Update GIGA Bench itself ----------------

    public async Task<bool> UpdateGigaAsync()
    {
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        var exe = Environment.ProcessPath;
        if (GigaAssetUrl == "" || exe == null)
        {
            status.Warning(loc["Upd_NoAsset"]);
            return false;
        }

        try
        {
            status.SetBusy(true);
            var newFile = Path.Combine(Path.GetTempPath(), "GIGA_Bench_new.exe");
            using (var response = await Http.GetAsync(GigaAssetUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? 0;
                await using var input = await response.Content.ReadAsStreamAsync();
                await using var output = File.Create(newFile);
                var buffer = new byte[1 << 16];
                long done = 0;
                int read;
                var last = DateTime.MinValue;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    done += read;
                    if (total > 0 && (DateTime.Now - last).TotalMilliseconds > 300)
                    {
                        last = DateTime.Now;
                        status.SetBusy(true, done * 100.0 / total);
                        status.Update(loc.Format("Upd_Downloading", (int)(done * 100 / total)));
                    }
                }
            }

            // A small script waits for GIGA Bench to close, replaces the exe and starts the new one
            var script = Path.Combine(Path.GetTempPath(), "giga_update.cmd");
            int pid = Environment.ProcessId;
            File.WriteAllText(script,
                "@echo off\r\n" +
                ":wait\r\n" +
                $"tasklist /FI \"PID eq {pid}\" | find \"{pid}\" >nul && (timeout /t 1 /nobreak >nul & goto wait)\r\n" +
                $"move /y \"{newFile}\" \"{exe}\" >nul\r\n" +
                $"start \"\" \"{exe}\"\r\n" +
                "del \"%~f0\"\r\n");

            Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{script}\"") { CreateNoWindow = true, UseShellExecute = false });
            status.Success(loc["Upd_Restarting"]);
            System.Windows.Application.Current.Shutdown();
            return true;
        }
        catch (Exception ex)
        {
            status.Error(loc.Format("Upd_Failed", ex.Message));
            return false;
        }
        finally
        {
            status.SetBusy(false);
        }
    }

    public void Raise()
    {
        void Run()
        {
            foreach (var n in new[] { nameof(IsChecking), nameof(LastCheck), nameof(GigaLatest), nameof(HelixLatest), nameof(Count) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }
        var d = System.Windows.Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) Run();
        else d.BeginInvoke(new Action(Run));
    }
}
