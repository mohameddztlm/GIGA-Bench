using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;

namespace GigaBench.Services;

public enum LogLevel { Info, Success, Warning, Error }

public sealed class LogEntry
{
    public DateTime Time { get; init; }
    public string Text { get; init; } = "";
    public LogLevel Level { get; init; }
    public string TimeText => Time.ToString("HH:mm:ss");
    public string Color => StatusService.ColorFor(Level);
}

/// <summary>
/// The always-visible status line at the bottom of the window plus the log panel.
/// Every message is also written to a daily log file.
/// Safe to call from any thread.
/// </summary>
public sealed class StatusService : INotifyPropertyChanged
{
    public static StatusService Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<LogEntry> Entries { get; } = new();

    public string LogFolder { get; }
    private readonly string _logFile;
    private readonly object _fileLock = new();

    private string _current = "";
    private string _currentColor = ColorFor(LogLevel.Info);
    private bool _isBusy;
    private double _progress;
    private bool _hasProgress;

    private StatusService()
    {
        LogFolder = Path.Combine(SettingsService.DataFolder, "logs");
        try { Directory.CreateDirectory(LogFolder); } catch { }
        _logFile = Path.Combine(LogFolder, $"giga_{DateTime.Now:yyyy-MM-dd}.log");
    }

    public string Current { get => _current; private set { _current = value; Raise(nameof(Current)); } }
    public string CurrentColor { get => _currentColor; private set { _currentColor = value; Raise(nameof(CurrentColor)); } }
    public bool IsBusy { get => _isBusy; private set { _isBusy = value; Raise(nameof(IsBusy)); Raise(nameof(IsIndeterminate)); } }
    public double Progress { get => _progress; private set { _progress = value; Raise(nameof(Progress)); } }
    public bool IsIndeterminate => _isBusy && !_hasProgress;

    public void Info(string text) => Add(text, LogLevel.Info);
    public void Success(string text) => Add(text, LogLevel.Success);
    public void Warning(string text) => Add(text, LogLevel.Warning);
    public void Error(string text) => Add(text, LogLevel.Error);

    /// <summary>Changes the status line only (no log entry), e.g. a download percentage.</summary>
    public void Update(string text) => RunOnUi(() => Current = text);

    /// <summary>Shows the busy bar. Pass a value 0-100 for a real percentage, or null for a moving bar.</summary>
    public void SetBusy(bool busy, double? progress = null)
    {
        RunOnUi(() =>
        {
            _hasProgress = progress.HasValue;
            Progress = progress ?? 0;
            IsBusy = busy;
        });
    }

    public static string ColorFor(LogLevel level) => level switch
    {
        LogLevel.Success => "#3DDC84",
        LogLevel.Warning => "#FFB020",
        LogLevel.Error => "#FF5A5F",
        _ => "#00B4FF",
    };

    private void Add(string text, LogLevel level)
    {
        var entry = new LogEntry { Time = DateTime.Now, Text = text, Level = level };
        try
        {
            lock (_fileLock)
                File.AppendAllText(_logFile, $"[{entry.TimeText}] [{level}] {text}{Environment.NewLine}");
        }
        catch { }

        RunOnUi(() =>
        {
            Entries.Add(entry);
            while (Entries.Count > 500) Entries.RemoveAt(0);
            Current = text;
            CurrentColor = entry.Color;
        });
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private static void RunOnUi(Action action)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) action();
        else d.BeginInvoke(action);
    }
}
