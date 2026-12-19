using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GigaBench.Services;

public enum GpuSupport { Unknown, Native, Supported, Supported32, MayWork, Experimental, Unsupported }

public sealed class GpuAdapter
{
    public string Name { get; init; } = "";
    public string Vendor { get; init; } = "";          // NVIDIA, AMD, Intel, Other
    public string DriverVersion { get; init; } = "";
    public long MemoryBytes { get; init; }
    public bool IsIntegrated { get; init; }
    public GpuSupport Support => GpuDetector.Classify(this);
}

/// <summary>
/// Finds the graphics cards (from the Windows driver registry, no extra software) and says how well
/// HelixSR supports them, following the GPU table on HelixSR's official page.
/// </summary>
public static class GpuDetector
{
    private const string DisplayClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    private static readonly string[] IgnoreNames =
    {
        "Microsoft Basic", "Virtual", "Remote", "Parsec", "Meta ", "OrayIdd", "Citrix", "Mirage", "Hyper-V", "Spacedesk",
    };

    private static List<GpuAdapter>? _cache;

    public static List<GpuAdapter> GetAdapters()
    {
        if (_cache != null) return _cache;
        var list = new List<GpuAdapter>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(DisplayClass);
            if (root != null)
            {
                foreach (var sub in root.GetSubKeyNames().Where(n => Regex.IsMatch(n, @"^\d{4}$")))
                {
                    try
                    {
                        using var k = root.OpenSubKey(sub);
                        var name = k?.GetValue("DriverDesc") as string;
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (IgnoreNames.Any(i => name.Contains(i, StringComparison.OrdinalIgnoreCase))) continue;

                        var device = (k!.GetValue("MatchingDeviceId") as string ?? "").ToUpperInvariant();
                        var vendor = device.Contains("VEN_10DE") ? "NVIDIA"
                                   : device.Contains("VEN_1002") ? "AMD"
                                   : device.Contains("VEN_8086") ? "Intel"
                                   : "Other";
                        var driver = k.GetValue("DriverVersion") as string ?? "";

                        list.Add(new GpuAdapter
                        {
                            Name = name.Trim(),
                            Vendor = vendor,
                            DriverVersion = vendor == "NVIDIA" ? NvidiaDriver(driver) : driver,
                            MemoryBytes = ReadMemory(k),
                            IsIntegrated = LooksIntegrated(vendor, name),
                        });
                    }
                    catch { }
                }
            }
        }
        catch { }

        // The same card can appear twice (old driver entries): keep one per name
        _cache = list.GroupBy(a => a.Name).Select(g => g.First()).ToList();
        return _cache;
    }

    /// <summary>The card games run on: a dedicated card if there is one, the biggest memory first.</summary>
    public static GpuAdapter? Primary()
    {
        var all = GetAdapters();
        return all.Where(a => !a.IsIntegrated).OrderByDescending(a => a.MemoryBytes).FirstOrDefault()
               ?? all.FirstOrDefault();
    }

    /// <summary>A laptop with a dedicated card and a built-in one: games must be set to the dedicated card.</summary>
    public static bool IsHybridLaptop()
    {
        var all = GetAdapters();
        return HasBattery() && all.Any(a => a.IsIntegrated) && all.Any(a => !a.IsIntegrated);
    }

    public static GpuSupport Classify(GpuAdapter a)
    {
        var n = a.Name.ToLowerInvariant();
        switch (a.Vendor)
        {
            case "NVIDIA":
                if (n.Contains("rtx")) return GpuSupport.Native;
                if (Regex.IsMatch(n, @"gtx\s*16\d\d")) return GpuSupport.Supported;
                if (Regex.IsMatch(n, @"gtx\s*10\d\d") || n.Contains("titan x")) return GpuSupport.Supported32;
                if (Regex.IsMatch(n, @"\bmx\s*[45]\d\d")) return GpuSupport.Supported;      // Turing, like GTX 16
                if (Regex.IsMatch(n, @"\bmx\s*[123]\d\d")) return GpuSupport.Supported32;   // Pascal, like GTX 10
                return GpuSupport.Unsupported;                                             // GTX 900 and older

            case "AMD":
            {
                var m = Regex.Match(n, @"rx\s*(\d)\d{3}");
                if (m.Success)
                {
                    return m.Groups[1].Value switch
                    {
                        "5" or "6" => GpuSupport.Supported,   // RDNA 1 / RDNA 2
                        "7" or "8" or "9" => GpuSupport.MayWork,  // RDNA 3 and newer
                        _ => GpuSupport.Unsupported,
                    };
                }
                if (Regex.IsMatch(n, @"rx\s*[45]\d\d\b") || n.Contains("vega") || n.Contains("radeon vii"))
                    return GpuSupport.Experimental;                       // Polaris / Vega
                if (Regex.IsMatch(n, @"\b6[0-9]0m\b")) return GpuSupport.Supported;   // 660M / 680M (RDNA 2)
                if (Regex.IsMatch(n, @"\b[78][0-9]0m\b")) return GpuSupport.MayWork;  // 760M / 780M / 880M / 890M
                if (n.Contains("radeon") && n.Contains("graphics")) return GpuSupport.Experimental;
                return GpuSupport.Unsupported;                            // R9 / R7 / HD and older
            }

            case "Intel":
                return n.Contains("arc") ? GpuSupport.MayWork : GpuSupport.Unsupported;

            default:
                return GpuSupport.Unknown;
        }
    }

    private static bool LooksIntegrated(string vendor, string name)
    {
        var n = name.ToLowerInvariant();
        if (vendor == "Intel") return !n.Contains("arc") || Regex.IsMatch(n, @"arc\(tm\)\s*graphics$|arc graphics$");
        if (vendor == "AMD")
            return !Regex.IsMatch(n, @"\brx\b|radeon vii|radeon pro") &&
                   (n.Contains("graphics") || Regex.IsMatch(n, @"\b\d{3}m\b"));
        return false;
    }

    private static long ReadMemory(RegistryKey k)
    {
        try
        {
            switch (k.GetValue("HardwareInformation.qwMemorySize"))
            {
                case long l: return l;
                case byte[] b when b.Length >= 8: return BitConverter.ToInt64(b, 0);
            }
            switch (k.GetValue("HardwareInformation.MemorySize"))
            {
                case int i: return (uint)i;
                case byte[] b when b.Length >= 4: return BitConverter.ToUInt32(b, 0);
            }
        }
        catch { }
        return 0;
    }

    /// <summary>"32.0.15.8180" -> "581.80" (the number NVIDIA shows).</summary>
    private static string NvidiaDriver(string raw)
    {
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        if (digits.Length < 5) return raw;
        var last = digits[^5..];
        return last[..3] + "." + last[3..];
    }

    private static bool HasBattery()
    {
        try
        {
            if (!GetSystemPowerStatus(out var s)) return false;
            return s.BatteryFlag != 128 && s.BatteryFlag != 255;   // 128 = no battery, 255 = unknown
        }
        catch { return false; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);
}
