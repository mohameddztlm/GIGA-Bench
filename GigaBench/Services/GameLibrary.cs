using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>The list of games shown in the library. Saved to games.json so it appears instantly next time.</summary>
public sealed class GameLibrary
{
    public static GameLibrary Instance { get; } = new();

    public ObservableCollection<GameInfo> Games { get; } = new();

    public bool IsScanning { get; private set; }

    private static string CacheFile => Path.Combine(SettingsService.DataFolder, "games.json");

    public void LoadCache()
    {
        try
        {
            if (!File.Exists(CacheFile)) return;
            var list = JsonSerializer.Deserialize<List<GameInfo>>(File.ReadAllText(CacheFile)) ?? new();
            foreach (var g in list.Where(g => Directory.Exists(g.InstallDir)))
                Games.Add(g);
            LoadImagesInBackground(Games.ToList());
        }
        catch (Exception ex)
        {
            StatusService.Instance.Warning(Loc.Instance.Format("Status_Error", ex.Message));
        }
    }

    public async Task ScanAsync()
    {
        if (IsScanning) return;
        IsScanning = true;
        var status = StatusService.Instance;
        var loc = Loc.Instance;
        var manual = Games.Where(g => g.Platform == "Manual").ToList();
        foreach (var m in manual) m.ExePath = "";   // choose the exe again with the latest rules
        status.SetBusy(true);

        try
        {
            var found = await Task.Run(() =>
            {
                var all = new List<GameInfo>();

                void Run(string platform, Func<List<GameInfo>> scan)
                {
                    status.Info(loc.Format("Status_Scan_Platform", platform));
                    try
                    {
                        var result = scan();
                        all.AddRange(result);
                        status.Info(loc.Format("Status_Scan_Found", platform, result.Count));
                    }
                    catch (Exception ex)
                    {
                        status.Warning(loc.Format("Status_Scan_Failed", platform, ex.Message));
                    }
                }

                Run("Steam", GameScanner.ScanSteam);
                Run("Epic", GameScanner.ScanEpic);
                Run("GOG", GameScanner.ScanGog);
                Run("Xbox", GameScanner.ScanXbox);
                Run(loc["Scan_OtherFolders"], GameScanner.ScanOtherFolders);
                all.AddRange(manual);

                // The same folder can show up twice (e.g. a game linked in two launchers)
                var unique = all
                    .GroupBy(g => Normalize(g.InstallDir))
                    .Select(x => x.First())
                    .ToList();

                int done = 0;
                Parallel.ForEach(unique, new ParallelOptions { MaxDegreeOfParallelism = 4 }, g =>
                {
                    GameInspector.Inspect(g);
                    int n = Interlocked.Increment(ref done);
                    status.SetBusy(true, n * 100.0 / Math.Max(1, unique.Count));
                    status.Info(loc.Format("Status_Scan_Inspect", g.Name, n, unique.Count));
                });

                return unique;
            });

            Games.Clear();
            foreach (var g in found.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
                Games.Add(g);

            SaveCache();
            LoadImagesInBackground(found);
            status.Success(loc.Format("Status_Scan_Done", found.Count));
        }
        catch (Exception ex)
        {
            status.Error(loc.Format("Status_Error", ex.Message));
        }
        finally
        {
            status.SetBusy(false);
            IsScanning = false;
        }
    }

    /// <summary>Adds a game chosen by hand and saves the list.</summary>
    public void AddManual(GameInfo game)
    {
        Games.Add(game);
        SaveCache();
        LoadImagesInBackground(new List<GameInfo> { game });
    }

    /// <summary>Returns the game already in the library for this folder, if any.</summary>
    public GameInfo? FindByFolder(string path)
    {
        var p = Normalize(path);
        return Games.FirstOrDefault(g =>
            Normalize(g.InstallDir) == p || Normalize(g.ExeDir) == p ||
            p.StartsWith(Normalize(g.InstallDir) + "\\"));
    }

    public void SaveCache()
    {
        try
        {
            Directory.CreateDirectory(SettingsService.DataFolder);
            var json = JsonSerializer.Serialize(Games.ToList(), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(CacheFile, json);
        }
        catch (Exception ex)
        {
            StatusService.Instance.Warning(Loc.Instance.Format("Status_Error", ex.Message));
        }
    }

    private static void LoadImagesInBackground(List<GameInfo> games)
    {
        Task.Run(() =>
        {
            foreach (var g in games)
            {
                var (poster, icon) = GameImages.Load(g);
                Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    g.PosterImage = poster;
                    g.IconImage = icon;
                }));
            }
        });
    }

    private static string Normalize(string path)
    {
        try { return Path.GetFullPath(path).TrimEnd('\\').ToLowerInvariant(); }
        catch { return path.ToLowerInvariant(); }
    }
}
