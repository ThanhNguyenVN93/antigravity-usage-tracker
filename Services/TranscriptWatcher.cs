using System.IO;

namespace AntigravityUsageTracker.Services;

// Watches BrainRoot for transcript.jsonl changes; raises Changed once after a 1.5s quiet period.
public sealed class TranscriptWatcher : IDisposable
{
    private readonly string? _root;
    private readonly TimeSpan _debounce;
    private FileSystemWatcher? _fsw;
    private Timer? _timer;
    private volatile bool _disposed;

    public event Action? Changed;

    public bool IsRunning => _fsw != null && !_disposed;

    public TranscriptWatcher(string? brainRoot = null, TimeSpan? debounce = null)
    {
        _root = brainRoot;
        _debounce = debounce ?? TimeSpan.FromMilliseconds(1500);
    }

    public bool Start()
    {
        if (_disposed) return false;
        if (_fsw != null) return true;
        try
        {
            var root = _root ?? TrackerPaths.BrainRoot;
            if (!Directory.Exists(root)) return false;

            var timer = new Timer(_ => { if (!_disposed) Changed?.Invoke(); }, null, Timeout.Infinite, Timeout.Infinite);
            var fsw = new FileSystemWatcher(root, "transcript.jsonl")
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
            };
            fsw.Changed += OnFsEvent;
            fsw.Created += OnFsEvent;
            fsw.Deleted += OnFsEvent;
            fsw.Renamed += (_, _) => Kick();
            fsw.Error += (_, e) => ErrorLog.Write("TranscriptWatcher", e.GetException());
            fsw.EnableRaisingEvents = true;
            _timer = timer;
            _fsw = fsw;
            return true;
        }
        catch (Exception ex)
        {
            _fsw?.Dispose();
            _fsw = null;
            _timer?.Dispose();
            _timer = null;
            ErrorLog.Write("TranscriptWatcher.Start", ex);
            return false;
        }
    }

    private void OnFsEvent(object sender, FileSystemEventArgs e) => Kick();

    private void Kick()
    {
        try { _timer?.Change(_debounce, Timeout.InfiniteTimeSpan); } catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        _disposed = true;
        _fsw?.Dispose();
        _timer?.Dispose();
    }
}
