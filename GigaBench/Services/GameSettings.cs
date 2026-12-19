using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using GigaBench.Models;

namespace GigaBench.Services;

/// <summary>
/// The picture settings of a game with HelixSR: read from and written to the game's own files
/// (OptiScaler.ini next to the game, HelixSR\helixsr.ini). Changing settings this way is allowed by
/// HelixSR's license ("changing settings through helixsr.ini is not modification").
/// The game must be restarted after a change.
/// </summary>
public static class GameSettings
{
    public static readonly (string Key, double Ratio)[] QualityModes =
    {
        ("game", 0), ("dlaa", 1.0), ("quality", 1.5), ("balanced", 1.7), ("performance", 2.0), ("ultra", 3.0),
    };

    public sealed class Values
    {
        public string Model { get; set; } = "E";          // E = DLSS 3.7 CNN, K = DLSS 4 Preset K
        public string Quality { get; set; } = "game";     // game, dlaa, quality, balanced, performance, ultra
        public bool SharpnessOn { get; set; }
        public double Sharpness { get; set; } = 0.3;
        public string DeepReuse { get; set; } = "auto";   // auto, exact, 1:2, 1:4
        public string Int8 { get; set; } = "auto";        // auto, on, off
        public string Reflex { get; set; } = "auto";      // auto, on, off
        public double Ratio { get; set; }                 // 0 = the game's choice
        public string NetworkResolution { get; set; } = "full";   // full or fast (HelixSR, Ultra Performance)
    }

    // ---------------- GIGA presets (several settings at once, per GPU) ----------------

    public sealed record Preset(string Key, string Model, double Ratio, string DeepReuse, string NetRes, bool SharpOn, double Sharp);

    /// <summary>
    /// GIGA Bench's levels. Starting values from HelixSR's own notes (DeepReuse up to ~23% faster,
    /// NetworkResolution fast ~30% less GPU time at Ultra Performance); the benchmark stage tunes them per GPU.
    /// </summary>
    public static Preset[] PresetsFor(GameInfo g)
    {
        var gpu = GpuDetector.Primary()?.Support ?? GpuSupport.Unknown;
        bool kOk = PresetKAvailable(g) && gpu is not (GpuSupport.Supported32 or GpuSupport.Unsupported or GpuSupport.Experimental);
        return new[]
        {
            new Preset("best", kOk ? "K" : "E", 1.5, "exact", "full", true, 0.2),
            new Preset("balanced", "E", 1.5, "1:2", "full", false, 0.3),
            new Preset("performance", "E", 1.7, "1:2", "full", false, 0.3),
            new Preset("max", "E", 2.0, "1:4", "fast", false, 0.3),
        };
    }

    /// <summary>The preset these values match, or "custom".</summary>
    public static string MatchPreset(GameInfo g, Values v)
    {
        foreach (var p in PresetsFor(g))
        {
            if (p.Model == v.Model && Math.Abs(p.Ratio - v.Ratio) < 0.01 &&
                p.DeepReuse.Equals(v.DeepReuse, StringComparison.OrdinalIgnoreCase) &&
                p.NetRes.Equals(v.NetworkResolution, StringComparison.OrdinalIgnoreCase) &&
                p.SharpOn == v.SharpnessOn)
                return p.Key;
        }
        return "custom";
    }

    public static void ApplyPreset(GameInfo g, string key)
    {
        var p = PresetsFor(g).First(x => x.Key == key);
        SetModel(g, p.Model);
        SetRatio(g, p.Ratio);
        SetDeepReuse(g, p.DeepReuse);
        SetNetworkResolution(g, p.NetRes);
        SetSharpness(g, p.SharpOn, p.Sharp);
    }

    // ---------------- Changes not applied yet ----------------

    /// <summary>When GIGA Bench last changed a game's settings (the game reads them only when it starts).</summary>
    public static readonly Dictionary<string, DateTime> ChangedAt = new(StringComparer.OrdinalIgnoreCase);

    private static void MarkChanged(GameInfo g)
    {
        lock (ChangedAt) ChangedAt[g.ExeDir] = DateTime.Now;
    }

    public static DateTime LastChange(string exeDir)
    {
        lock (ChangedAt) return ChangedAt.TryGetValue(exeDir, out var t) ? t : DateTime.MinValue;
    }

    private static string OptiIni(GameInfo g) => Path.Combine(g.ExeDir, "OptiScaler.ini");
    private static string HelixDir(GameInfo g) => Path.Combine(g.ExeDir, "HelixSR");

    public static bool PresetKAvailable(GameInfo g) =>
        File.Exists(Path.Combine(HelixDir(g), "k", "helixsr.dll")) || ReadModel(g) == "K";

    // ---------------- Read ----------------

    public static Values Read(GameInfo g)
    {
        var v = new Values { Model = ReadModel(g) };
        var ini = ReadLines(OptiIni(g));

        if (Get(ini, "UpscaleRatio", "UpscaleRatioOverrideEnabled") == "true" &&
            double.TryParse(Get(ini, "UpscaleRatio", "UpscaleRatioOverrideValue"), NumberStyles.Float, CultureInfo.InvariantCulture, out var r))
        {
            v.Ratio = r;
            v.Quality = QualityModes.Where(q => q.Ratio > 0).OrderBy(q => Math.Abs(q.Ratio - r)).First().Key;
        }
        var hxIni = ReadLines(Path.Combine(HelixDir(g), "helixsr.ini"));
        v.NetworkResolution = Get(hxIni, "Upscaling", "NetworkResolution") is { Length: > 0 } nr ? nr : "full";

        v.SharpnessOn = Get(ini, "Sharpness", "OverrideSharpness") == "true";
        if (double.TryParse(Get(ini, "Sharpness", "Sharpness"), NumberStyles.Float, CultureInfo.InvariantCulture, out var s))
            v.Sharpness = Math.Clamp(s, 0, 1);

        v.DeepReuse = Get(ini, "HelixSR", "DeepReuse") is { Length: > 0 } d ? d : "auto";
        v.Int8 = Get(ini, "HelixSR", "Int8") is { Length: > 0 } i ? i : "auto";
        v.Reflex = Get(ini, "fakenvapi", "ForceReflex") switch { "1" => "off", "2" => "on", _ => "auto" };
        return v;
    }

    private static string ReadModel(GameInfo g)
    {
        var ini = Path.Combine(HelixDir(g), "helixsr.ini");
        try
        {
            return File.Exists(ini) && File.ReadAllLines(ini).Any(l => Regex.IsMatch(l, @"^\s*Model\s*=\s*K", RegexOptions.IgnoreCase))
                ? "K" : "E";
        }
        catch { return "E"; }
    }

    // ---------------- Write ----------------

    public static void SetQuality(GameInfo g, string mode)
    {
        var ratio = QualityModes.FirstOrDefault(q => q.Key == mode).Ratio;
        Edit(g, ini =>
        {
            if (ratio <= 0)
            {
                Set(ini, "UpscaleRatio", "UpscaleRatioOverrideEnabled", "auto");
                Set(ini, "UpscaleRatio", "UpscaleRatioOverrideValue", "auto");
            }
            else
            {
                Set(ini, "UpscaleRatio", "UpscaleRatioOverrideEnabled", "true");
                Set(ini, "UpscaleRatio", "UpscaleRatioOverrideValue", ratio.ToString("0.0#", CultureInfo.InvariantCulture));
            }
        });
    }

    public static void SetRatio(GameInfo g, double ratio)
    {
        if (ratio <= 0) { SetQuality(g, "game"); return; }
        var key = QualityModes.FirstOrDefault(q => q.Ratio > 0 && Math.Abs(q.Ratio - ratio) < 0.01).Key;
        if (key != null) { SetQuality(g, key); return; }
        Edit(g, ini =>
        {
            Set(ini, "UpscaleRatio", "UpscaleRatioOverrideEnabled", "true");
            Set(ini, "UpscaleRatio", "UpscaleRatioOverrideValue", ratio.ToString("0.0#", CultureInfo.InvariantCulture));
        });
    }

    /// <summary>HelixSR's own setting, kept in HelixSR\helixsr.ini (HelixSR Scaler keeps settings it does not manage).</summary>
    public static void SetNetworkResolution(GameInfo g, string value)
    {
        var file = Path.Combine(HelixDir(g), "helixsr.ini");
        var lines = ReadLines(file);
        Set(lines, "Upscaling", "NetworkResolution", value);
        File.WriteAllLines(file, lines);
        MarkChanged(g);
    }

    public static void SetSharpness(GameInfo g, bool on, double value)
    {
        Edit(g, ini =>
        {
            Set(ini, "Sharpness", "OverrideSharpness", on ? "true" : "auto");
            Set(ini, "Sharpness", "Sharpness", on ? Math.Clamp(value, 0, 1).ToString("0.00", CultureInfo.InvariantCulture) : "auto");
        });
    }

    public static void SetDeepReuse(GameInfo g, string value) => Edit(g, ini => Set(ini, "HelixSR", "DeepReuse", value));

    public static void SetInt8(GameInfo g, string value) => Edit(g, ini => Set(ini, "HelixSR", "Int8", value));

    public static void SetReflex(GameInfo g, string value) =>
        Edit(g, ini => Set(ini, "fakenvapi", "ForceReflex", value switch { "on" => "2", "off" => "1", _ => "auto" }));

    /// <summary>
    /// Switches between DLSS 3.7 (Model E) and DLSS 4 (Preset K) in this game: the DLL the game loads is
    /// HelixSR\helixsr.dll, so the chosen network is put there (the same way GIGA Bench's first version did).
    /// </summary>
    public static void SetModel(GameInfo g, string model)
    {
        var hx = HelixDir(g);
        var k = Path.Combine(hx, "k");
        var e = Path.Combine(hx, "e");
        var dll = Path.Combine(hx, "helixsr.dll");
        var iniFile = Path.Combine(hx, "helixsr.ini");
        if (!File.Exists(dll)) throw new FileNotFoundException(dll);

        var ini = File.Exists(iniFile) ? File.ReadAllLines(iniFile).ToList() : new List<string>();
        bool isK = ReadModel(g) == "K";

        if (model == "K" && !isK)
        {
            var kDll = Path.Combine(k, "helixsr.dll");
            if (!File.Exists(kDll)) throw new FileNotFoundException(Loc.Instance["Settings_KNotBuilt"]);
            Directory.CreateDirectory(e);
            File.Move(dll, Path.Combine(e, "helixsr.dll"), true);
            File.Copy(kDll, dll, true);
            foreach (var f in Directory.EnumerateFiles(k).Where(f => Path.GetFileName(f).StartsWith("helixsr_modelk", StringComparison.OrdinalIgnoreCase)))
                File.Copy(f, Path.Combine(hx, Path.GetFileName(f)), true);
            ini.RemoveAll(l => Regex.IsMatch(l, @"^\s*\[Network\]\s*$") || Regex.IsMatch(l, @"^\s*Model\s*=", RegexOptions.IgnoreCase));
            ini.Add("[Network]");
            ini.Add("Model = K");
            File.WriteAllLines(iniFile, ini);
        }
        else if (model == "E" && isK)
        {
            var saved = Path.Combine(e, "helixsr.dll");
            if (File.Exists(saved))
            {
                File.Move(saved, dll, true);
                try { Directory.Delete(e, true); } catch { }
            }
            foreach (var f in Directory.EnumerateFiles(hx).Where(f => Path.GetFileName(f).StartsWith("helixsr_modelk", StringComparison.OrdinalIgnoreCase)))
                File.Delete(f);
            ini.RemoveAll(l => Regex.IsMatch(l, @"^\s*\[Network\]\s*$") || Regex.IsMatch(l, @"^\s*Model\s*=", RegexOptions.IgnoreCase));
            File.WriteAllLines(iniFile, ini);
        }

        MarkChanged(g);

        // HelixSR does not use OptiScaler's render preset override
        Edit(g, lines =>
        {
            Set(lines, "DLSS", "RenderPresetOverride", "auto");
            Set(lines, "DLSS", "RenderPresetForAll", "auto");
        });
    }

    // ---------------- Launch ----------------

    /// <summary>Starts the game from its launcher when it has one (so overlays and DRM work), else its exe.</summary>
    public static void Launch(GameInfo g)
    {
        string? uri = g.Platform switch
        {
            "Steam" when g.SteamAppId != "" => $"steam://rungameid/{g.SteamAppId}",
            "Epic" when g.Id.StartsWith("epic:") => $"com.epicgames.launcher://apps/{Uri.EscapeDataString(g.Id[5..])}?action=launch&silent=true",
            _ => null,
        };

        if (uri != null)
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            return;
        }
        Process.Start(new ProcessStartInfo(g.ExePath)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(g.ExePath) ?? g.ExeDir,
        });
    }

    // ---------------- INI helpers (keep comments and order) ----------------

    private static List<string> ReadLines(string file)
    {
        try { return File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>(); }
        catch { return new List<string>(); }
    }

    private static void Edit(GameInfo g, Action<List<string>> change)
    {
        var file = OptiIni(g);
        if (!File.Exists(file)) throw new FileNotFoundException(file);
        var lines = File.ReadAllLines(file).ToList();
        change(lines);
        File.WriteAllLines(file, lines);
        MarkChanged(g);
    }

    private static string Get(List<string> lines, string section, string key)
    {
        bool inSection = false;
        foreach (var line in lines)
        {
            var m = Regex.Match(line, @"^\s*\[(.+?)\]\s*$");
            if (m.Success) { inSection = m.Groups[1].Value.Equals(section, StringComparison.OrdinalIgnoreCase); continue; }
            if (!inSection) continue;
            var kv = Regex.Match(line, @"^\s*" + Regex.Escape(key) + @"\s*=\s*(.*?)\s*$", RegexOptions.IgnoreCase);
            if (kv.Success) return kv.Groups[1].Value.ToLowerInvariant();
        }
        return "";
    }

    private static void Set(List<string> lines, string section, string key, string value)
    {
        int sectionLine = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            var m = Regex.Match(lines[i], @"^\s*\[(.+?)\]\s*$");
            if (m.Success)
            {
                if (sectionLine >= 0) break;   // end of our section: key not found in it
                if (m.Groups[1].Value.Equals(section, StringComparison.OrdinalIgnoreCase)) sectionLine = i;
                continue;
            }
            if (sectionLine >= 0 && Regex.IsMatch(lines[i], @"^\s*" + Regex.Escape(key) + @"\s*=", RegexOptions.IgnoreCase))
            {
                lines[i] = $"{key}={value}";
                return;
            }
        }

        if (sectionLine < 0)
        {
            lines.Add("");
            lines.Add($"[{section}]");
            lines.Add($"{key}={value}");
        }
        else
        {
            lines.Insert(sectionLine + 1, $"{key}={value}");
        }
    }
}
