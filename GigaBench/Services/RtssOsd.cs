using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace GigaBench.Services;

/// <summary>
/// Writes text into RivaTuner Statistics Server's on-screen display (the overlay MSI Afterburner uses), through
/// RTSS's public shared memory "RTSSSharedMemoryV2". RTSS draws it in every game mode, also exclusive full screen.
/// Text must be ASCII; RTSS tags like &lt;C=RRGGBB&gt; (colour) and &lt;P=x,y&gt; (position) work.
/// </summary>
public static class RtssOsd
{
    private const string Owner = "GIGA_Bench";

    public enum State { Running, InstalledNotRunning, NotInstalled }

    private static readonly string[] RtssPaths =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "RivaTuner Statistics Server", "RTSS.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RivaTuner Statistics Server", "RTSS.exe"),
    };

    public static string? RtssExe => RtssPaths.FirstOrDefault(File.Exists);

    public static State GetState()
    {
        if (Process.GetProcessesByName("RTSS").Length > 0) return State.Running;
        return RtssExe != null ? State.InstalledNotRunning : State.NotInstalled;
    }

    /// <summary>Starts RTSS when it is installed but closed.</summary>
    public static bool StartRtss()
    {
        var exe = RtssExe;
        if (exe == null) return false;
        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
            return true;
        }
        catch { return false; }
    }

    public static bool Update(string text)
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2");
            using var view = map.CreateViewAccessor();
            if (view.ReadUInt32(0) != 0x52545353) return false;   // "RTSS"

            uint version = view.ReadUInt32(4);
            uint entrySize = view.ReadUInt32(20);
            uint offset = view.ReadUInt32(24);
            uint count = view.ReadUInt32(28);

            // First our own slot, else a free one (slot 0 belongs to RTSS)
            for (int pass = 0; pass < 2; pass++)
            {
                for (uint i = 1; i < count; i++)
                {
                    long entry = offset + i * entrySize;
                    var owner = ReadString(view, entry + 256, 256);
                    if ((pass == 0 && owner == Owner) || (pass == 1 && owner.Length == 0))
                    {
                        if (pass == 1) WriteString(view, entry + 256, Owner, 256);
                        if (version >= 0x00020007) WriteString(view, entry + 512, text, 4096);
                        else WriteString(view, entry, text, 256);
                        view.Write(32, view.ReadUInt32(32) + 1);   // tell RTSS the text changed
                        return true;
                    }
                }
            }
        }
        catch { }
        return false;
    }

    public static void Release()
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2");
            using var view = map.CreateViewAccessor();
            uint version = view.ReadUInt32(4);
            uint entrySize = view.ReadUInt32(20);
            uint offset = view.ReadUInt32(24);
            uint count = view.ReadUInt32(28);
            for (uint i = 1; i < count; i++)
            {
                long entry = offset + i * entrySize;
                if (ReadString(view, entry + 256, 256) != Owner) continue;
                WriteString(view, entry, "", 256);
                if (version >= 0x00020007) WriteString(view, entry + 512, "", 4096);
                WriteString(view, entry + 256, "", 256);
                view.Write(32, view.ReadUInt32(32) + 1);
            }
        }
        catch { }
    }

    private static string ReadString(MemoryMappedViewAccessor view, long position, int size)
    {
        var bytes = new byte[size];
        view.ReadArray(position, bytes, 0, size);
        int end = Array.IndexOf(bytes, (byte)0);
        return Encoding.ASCII.GetString(bytes, 0, end < 0 ? size : end);
    }

    private static void WriteString(MemoryMappedViewAccessor view, long position, string text, int size)
    {
        var bytes = new byte[size];
        var src = Encoding.ASCII.GetBytes(text ?? "");
        Array.Copy(src, bytes, Math.Min(src.Length, size - 1));
        view.WriteArray(position, bytes, 0, size);
    }
}
