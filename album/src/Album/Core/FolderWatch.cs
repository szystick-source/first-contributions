namespace Album.Core;

/// <summary>Pilnuje folderu. Zdarzenia systemu dają szybkość, a zegar pewność (dyski sieciowe, zgubione zdarzenia).</summary>
public sealed class FolderWatch : IDisposable
{
    readonly FileSystemWatcher? _fs;
    readonly Timer _timer;
    readonly Action _changed;

    public FolderWatch(string folder, Action changed)
    {
        _changed = changed;
        _timer = new Timer(_ => _changed(), null, 20_000, 20_000);
        try
        {
            _fs = new FileSystemWatcher(folder)
            {
                IncludeSubdirectories = true, InternalBufferSize = 64 * 1024,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite,
            };
            _fs.Created += (_, _) => Soon(); _fs.Changed += (_, _) => Soon();
            _fs.Deleted += (_, _) => Soon(); _fs.Renamed += (_, _) => Soon();
            _fs.Error += (_, _) => Soon();
            _fs.EnableRaisingEvents = true;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { _fs = null; }
    }

    /// <summary>Odczekaj chwilę ciszy, bo kopiowanie wielu plików sypie zdarzeniami.</summary>
    public void Soon() { try { _timer.Change(1200, 20_000); } catch (ObjectDisposedException) { } }

    public void Dispose() { _fs?.Dispose(); _timer.Dispose(); }
}
