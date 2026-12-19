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

    // ---------------- Build (HelixSR's own setup) ----------------

    /// <summary>
    /// Opens HelixSR's setup in its own window. The user answers its questions there (including
    /// agreeing to download NVIDIA's DLSS file). We watch for the built network.
    /// </summary>
    public async Task<bool> RunSetupAsync()
    {
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        if (Folder == "") return false;

        var ps1 = Path.Combine(Folder, "helixsr-setup.ps1");
        var bat = Path.Combine(Folder, "helixsr-setup.bat");
        var psi = File.Exists(ps1)
            ? new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{ps1}\"")
            : new ProcessStartInfo("cmd.exe", $"/c \"\"{bat}\"\"");
        psi.WorkingDirectory = Folder;
        psi.UseShellExecute = true;

        Process? process;
        try
        {
            process = Process.Start(psi);
        }
        catch (Exception ex)
        {
            status.Error(loc.Format("Status_Error", ex.Message));
            return false;
        }

        IsSetupRunning = true;
        RaiseAll();
        status.SetBusy(true);
        status.Info(loc["Helix_SetupStarted"]);

        bool builtBefore = IsBuiltIn(Folder);
        bool announced = false;
        try
        {
            while (process != null && !process.HasExited)
            {
                await Task.Delay(2000);
                if (!announced && !builtBefore && IsBuiltIn(Folder))
                {
                    announced = true;
                    status.Success(loc["Helix_BuiltCloseWindow"]);
                }
            }
        }
        finally
        {
            IsSetupRunning = false;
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
            foreach (var name in new[] { nameof(Folder), nameof(Version), nameof(IsBuilt), nameof(HasPresetK), nameof(IsBusy), nameof(IsSetupRunning) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        var d = System.Windows.Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) Run();
        else d.BeginInvoke(new Action(Run));
    }
}
