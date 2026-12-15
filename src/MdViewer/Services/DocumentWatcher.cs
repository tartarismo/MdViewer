using System.IO;

namespace MdViewer.Services;

/// <summary>
/// Osserva un file e notifica le modifiche con debounce. Gli editor spesso salvano con
/// file temporaneo + rename e generano più eventi: si osserva la cartella filtrando per nome.
/// </summary>
internal sealed class DocumentWatcher : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly Timer _timer;
    private readonly string _fileName;
    private readonly Action _onChanged;

    public DocumentWatcher(string path, Action onChanged, int debounceMs = 300)
    {
        _onChanged = onChanged;
        _fileName = Path.GetFileName(path);
        _timer = new Timer(_ => _onChanged(), null, Timeout.Infinite, Timeout.Infinite);

        _watcher = new FileSystemWatcher(Path.GetDirectoryName(path)!)
        {
            Filter = "*",
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
            IncludeSubdirectories = false,
        };
        _watcher.Changed += OnEvent;
        _watcher.Created += OnEvent;
        _watcher.Deleted += OnEvent;
        _watcher.Renamed += (s, e) =>
        {
            if (Matches(e.Name) || Matches(e.OldName)) Schedule(debounceMs);
        };
        _watcher.Error += (_, _) => Schedule(debounceMs);
        _debounceMs = debounceMs;
        _watcher.EnableRaisingEvents = true;
    }

    private readonly int _debounceMs;

    private void OnEvent(object sender, FileSystemEventArgs e)
    {
        if (Matches(e.Name)) Schedule(_debounceMs);
    }

    private bool Matches(string? name) => string.Equals(name, _fileName, StringComparison.OrdinalIgnoreCase);

    private void Schedule(int ms) => _timer.Change(ms, Timeout.Infinite);

    public void Dispose()
    {
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _timer.Dispose();
    }
}
