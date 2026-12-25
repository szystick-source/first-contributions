using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using LibVLCSharp.Shared;
using SkiaSharp;

namespace Album.Media;

/// <summary>Odtwarza filmik wewnątrz okna: VLC oddaje klatki do pamięci, dźwięk gra normalnie.</summary>
public sealed class Film : IDisposable
{
    static readonly Lazy<LibVLC?> Engine = new(() =>
    {
        try
        {
            var local = Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64");
            if (Directory.Exists(local)) LibVLCSharp.Shared.Core.Initialize(local); else LibVLCSharp.Shared.Core.Initialize();
            // Bez sieci: żadnego dociągania okładek ani opisów.
            return new LibVLC("--no-metadata-network-access", "--no-video-title-show", "--no-stats", "--no-lua", "--quiet", "--no-snapshot-preview");
        }
        catch (Exception e) when (e is VLCException or DllNotFoundException or BadImageFormatException) { return null; }
    });

    readonly MediaPlayer _player;
    readonly int _maxSide;
    readonly Lock _lock = new();
    // VLC trzyma wskaźniki na te funkcje, więc muszą żyć tak długo jak odtwarzacz.
    readonly MediaPlayer.LibVLCVideoFormatCb _format; readonly MediaPlayer.LibVLCVideoCleanupCb _cleanup;
    readonly MediaPlayer.LibVLCVideoLockCb _lockCb; readonly MediaPlayer.LibVLCVideoDisplayCb _display;
    nint _buffer; int _w, _h, _stride;
    bool _closed;

    public event Action? Frame;
    public event Action? Ended;
    public event Action? Failed;

    Film(LibVLC vlc, string path, int maxSide, bool silent)
    {
        _maxSide = maxSide;
        _player = new MediaPlayer(vlc) { EnableKeyInput = false, EnableMouseInput = false };
        using var media = new LibVLCSharp.Shared.Media(vlc, path, FromType.FromPath);
        if (silent) media.AddOption(":no-audio");
        _player.Media = media;
        _format = OnFormat; _cleanup = (ref nint _) => { }; _lockCb = OnLock; _display = (_, _) => Frame?.Invoke();
        _player.SetVideoFormatCallbacks(_format, _cleanup);
        _player.SetVideoCallbacks(_lockCb, null, _display);
        _player.EndReached += (_, _) => Ended?.Invoke();
        _player.EncounteredError += (_, _) => Failed?.Invoke();
    }

    /// <summary>Pierwsze uruchomienie odtwarzacza trwa, więc robimy je w tle, zanim ktoś kliknie filmik.</summary>
    public static void WarmUp() => Task.Run(() => Engine.Value);
    public static Film? Open(string path, int maxSide, bool silent = false) => Engine.Value is { } vlc ? new Film(vlc, path, maxSide, silent) : null;

    public void Play() { if (!_player.Play()) Failed?.Invoke(); }
    public void SetPaused(bool p) => _player.SetPause(p);
    public bool HasSound => _player.AudioTrackCount > 0;
    public long TimeMs => _player.Time;
    /// <summary>Miejsce w filmiku od 0 do 1.</summary>
    public double Position { get => _player.Position; set => _player.Position = (float)Math.Clamp(value, 0, .995); }

    uint OnFormat(ref nint opaque, nint chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
    {
        Marshal.Copy("RV32"u8.ToArray(), 0, chroma, 4);
        var k = Math.Min(1.0, _maxSide / (double)Math.Max(width, height));
        lock (_lock)
        {
            _w = Math.Max(2, (int)(width * k) & ~1); _h = Math.Max(2, (int)(height * k) & ~1);
            _stride = _w * 4 + 31 & ~31;
            Free();
            unsafe { _buffer = (nint)NativeMemory.AlignedAlloc((nuint)(_stride * (_h + 2)), 32); }
            width = (uint)_w; height = (uint)_h; pitches = (uint)_stride; lines = (uint)_h;
        }
        return 1;
    }

    nint OnLock(nint opaque, nint planes) { Marshal.WriteIntPtr(planes, _buffer); return 0; }

    /// <summary>Kopiuje ostatnią klatkę do obrazu na ekranie; tworzy nowy, gdy zmienił się rozmiar.</summary>
    public unsafe WriteableBitmap? CopyFrame(WriteableBitmap? into)
    {
        lock (_lock)
        {
            if (_closed || _buffer == 0) return into;
            if (into is null || into.PixelSize != new PixelSize(_w, _h))
                into = new WriteableBitmap(new PixelSize(_w, _h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
            using var fb = into.Lock();
            for (var y = 0; y < _h; y++)
                Buffer.MemoryCopy((byte*)_buffer + y * _stride, (byte*)fb.Address + y * fb.RowBytes, fb.RowBytes, _w * 4);
            return into;
        }
    }

    unsafe SKBitmap? CopySk()
    {
        lock (_lock)
        {
            if (_buffer == 0) return null;
            var b = new SKBitmap(new SKImageInfo(_w, _h, SKColorType.Bgra8888, SKAlphaType.Opaque));
            for (var y = 0; y < _h; y++)
                Buffer.MemoryCopy((byte*)_buffer + y * _stride, (byte*)b.GetPixels() + y * b.RowBytes, b.RowBytes, _w * 4);
            return b;
        }
    }

    static readonly SemaphoreSlim OneAtATime = new(1);

    /// <summary>Pierwsza klatka filmiku na kartkę albumu.</summary>
    public static SKBitmap? Poster(string path, int maxSide)
    {
        OneAtATime.Wait();
        try
        {
            using var film = Open(path, maxSide, silent: true);
            if (film is null) return null;
            using var got = new ManualResetEventSlim();
            SKBitmap? shot = null;
            film.Frame += () => { if (!got.IsSet) { shot = film.CopySk(); got.Set(); } };
            film.Failed += got.Set; film.Ended += got.Set;
            film.Play();
            got.Wait(8000);
            return shot;
        }
        finally { OneAtATime.Release(); }
    }

    void Free() { unsafe { if (_buffer != 0) NativeMemory.AlignedFree((void*)_buffer); _buffer = 0; } }

    public void Dispose()
    {
        lock (_lock) { if (_closed) return; _closed = true; }
        // Stop czeka na wątki VLC, więc nigdy na wątku okna.
        var t = Task.Run(() => { _player.Stop(); _player.Dispose(); lock (_lock) Free(); });
        Closing.Add(t);
    }

    static readonly System.Collections.Concurrent.ConcurrentBag<Task> Closing = [];
    public static void WaitForAll() => Task.WaitAll(Closing.ToArray(), 2000);
}
