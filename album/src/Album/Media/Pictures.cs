using System.Security.Cryptography;
using System.Text;
using Album.Core;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Album.Media;

/// <summary>Miniatury: z pamięci, z dysku programu albo świeżo z oryginału. Zawsze poza wątkiem okna.</summary>
public sealed class Pictures : IDisposable
{
    const int Side = 960, Keep = 70;
    readonly string _dir;
    readonly Lock _lock = new();
    readonly Dictionary<string, (Bitmap Pic, LinkedListNode<string> Node)> _ready = [];
    readonly LinkedList<string> _age = new();
    readonly Dictionary<string, Task<Bitmap?>> _loading = [];
    readonly int _slots = Math.Clamp(Environment.ProcessorCount - 1, 1, 4);
    readonly Stack<Action> _waiting = new();
    int _running;
    static long _quietUntil;
    CancellationTokenSource _fill = new();

    public Pictures(string dataDir) { _dir = Path.Combine(dataDir, "miniatury"); Directory.CreateDirectory(_dir); Tones = new Tones(dataDir); }

    public Tones Tones { get; }

    static string Id(MediaItem i) => Tones.Id(i);
    string CacheFile(MediaItem i)
    {
        var h = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Id(i))));
        return Path.Combine(_dir, h[..2], h + ".jpg");
    }

    public Bitmap? Ready(MediaItem i)
    {
        lock (_lock)
        {
            if (!_ready.TryGetValue(Id(i), out var e)) return null;
            _age.Remove(e.Node); _age.AddLast(e.Node);
            return e.Pic;
        }
    }

    public Task<Bitmap?> Get(MediaItem i)
    {
        if (Ready(i) is { } b) return Task.FromResult<Bitmap?>(b);
        lock (_lock)
        {
            if (_loading.TryGetValue(Id(i), out var t)) return t;
            var done = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
            // Stos, nie kolejka: przy szybkim kartkowaniu najpierw to, na co patrzysz teraz.
            _waiting.Push(() => done.SetResult(Load(i)));
            if (_running < _slots) { _running++; Task.Run(Work); }
            return _loading[Id(i)] = done.Task;
        }
    }

    void Work()
    {
        while (true)
        {
            Action job;
            lock (_lock) { if (!_waiting.TryPop(out job!)) { _running--; return; } }
            var usual = Thread.CurrentThread.Priority; Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; // ruch na ekranie ma pierwszeństwo
            try { job(); } finally { Thread.CurrentThread.Priority = usual; }
        }
    }

    Bitmap? Load(MediaItem i)
    {
        try
        {
            using var sk = Small(i);
            if (sk is null) return null;
            Tones.Learn(i, sk);
            var pic = Decoder.ToAvalonia(sk);
            lock (_lock)
            {
                _ready[Id(i)] = (pic, _age.AddLast(Id(i)));
                // Usunięte obrazy sprząta .NET, bo kartka może je jeszcze pokazywać.
                while (_age.Count > Keep) { _ready.Remove(_age.First!.Value); _age.RemoveFirst(); }
            }
            return pic;
        }
        catch (Exception) { return null; } // jedno dziwne zdjęcie nie może zatrzymać pozostałych
        finally { lock (_lock) _loading.Remove(Id(i)); }
    }

    /// <summary>Praca w tle ustępuje przewracaniu kartek.</summary>
    public static void Quiet() => Interlocked.Exchange(ref _quietUntil, Environment.TickCount64 + 1500);

    SKBitmap? Small(MediaItem i)
    {
        var file = CacheFile(i);
        if (File.Exists(file) && SKBitmap.Decode(file) is { } cached) return cached;
        return Make(i, file);
    }

    static SKBitmap? Make(MediaItem i, string file)
    {
        try
        {
            var b = i.Kind == MediaKind.Film ? Film.Poster(i.FullPath, Side) : Decoder.Photo(i.FullPath, Side);
            if (b is null) return null;
            try
            {
                using var jpg = b.Encode(SKEncodedImageFormat.Jpeg, 84);
                SafeFile.Write(file, jpg.ToArray());
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* brak miejsca: pokażemy bez zapisu */ }
            return b;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ImageMagick.MagickException) { return null; }
    }

    /// <summary>Spokojnie, w tle, przygotuj miniatury całego albumu, żeby skok w dowolny rok był natychmiastowy.</summary>
    public void FillInBackground(IReadOnlyList<MediaItem> items)
    {
        _fill.Cancel();
        var stop = (_fill = new CancellationTokenSource()).Token;
        var todo = new System.Collections.Concurrent.ConcurrentQueue<MediaItem>(
            // Najpierw co ósme z całego albumu: oś czasu szybko dostaje kolory. Potem reszta, najnowsze najpierw.
            items.Reverse().Select((i, n) => (i, n)).OrderBy(x => x.n % 8 == 0 ? 0 : 1).Select(x => x.i));
        for (var n = Math.Max(1, Environment.ProcessorCount / 2); n > 0; n--)
            new Thread(() =>
            {
                while (todo.TryDequeue(out var i))
                {
                    while (!stop.IsCancellationRequested && (_running > 0 || Environment.TickCount64 < Interlocked.Read(ref _quietUntil))) Thread.Sleep(60);
                    if (stop.IsCancellationRequested) return;
                    var f = CacheFile(i);
                    if (i.Broken) continue;
                    if (File.Exists(f)) { if (Tones.Of(i) is null) Tones.LearnFrom(i, f); continue; }
                    using var b = Make(i, f); if (b is not null) Tones.Learn(i, b);
                }
                Tones.Save();
            }) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "miniatury" }.Start();
    }

    /// <summary>Duża wersja do oglądania na całym oknie.</summary>
    public static Task<Bitmap?> Large(MediaItem i, int side) => Task.Run(() =>
    {
        try { using var b = Decoder.Photo(i.FullPath, side); return b is null ? null : Decoder.ToAvalonia(b); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ImageMagick.MagickException) { return null; }
    });

    public void Dispose() { _fill.Cancel(); Tones.Save(); }
}
