using System.Collections.Concurrent;
using System.Text.Json;
using Album.Core;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Album.Media;

/// <summary>Z każdego zdjęcia zostaje 6 na 6 plam koloru. Tyle wystarcza, by narysować oś czasu i rozmyty zarys zdjęcia, zanim się wczyta.</summary>
public sealed class Tones
{
    public const int N = 6;
    readonly string _file; readonly ConcurrentDictionary<string, byte[]> _all = new(); readonly ConcurrentDictionary<string, Bitmap> _blurs = new();
    readonly Timer _tell; int _fresh; long _told;
    /// <summary>Doszły nowe kolory. Woła spoza wątku okna i nie częściej niż co chwilę.</summary>
    public event Action? Changed;

    public Tones(string dir)
    {
        _file = Path.Combine(dir, "barwy.json"); _tell = new Timer(_ => Tell());
        try { foreach (var (k, v) in JsonSerializer.Deserialize<Dictionary<string, byte[]>>(File.ReadAllBytes(_file)) ?? []) if (v.Length == N * N * 3) _all[k] = v; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { /* policzy się od nowa */ }
    }

    public static string Id(MediaItem i) => $"{i.Key}|{i.MTimeTicks}";
    public byte[]? Of(MediaItem i) => _all.GetValueOrDefault(Id(i));

    public void Learn(MediaItem i, SKBitmap b)
    {
        if (_all.ContainsKey(Id(i)) || b.Width < N || b.Height < N) return;
        _all[Id(i)] = Count(b); Interlocked.Increment(ref _fresh);
        // Pierwsze kolory od razu, potem paczkami, żeby nie przerysowywać osi przy każdym zdjęciu.
        _tell.Change((int)Math.Clamp(700 - (Environment.TickCount64 - Interlocked.Read(ref _told)), 30, 700), Timeout.Infinite);
    }

    /// <summary>Tylko z gotowej miniatury, pomniejszonej już przy czytaniu.</summary>
    public void LearnFrom(MediaItem i, string jpg)
    {
        try
        {
            using var codec = SKCodec.Create(jpg); if (codec is null) return;
            var size = codec.GetScaledDimensions(.125f); using var b = SKBitmap.Decode(codec, codec.Info.WithSize(size.Width, size.Height)); if (b is not null) Learn(i, b);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static byte[] Count(SKBitmap b)
    {
        var sum = new long[N * N * 4]; int sx = Math.Max(1, b.Width / 60), sy = Math.Max(1, b.Height / 60);
        for (var y = 0; y < b.Height; y += sy)
            for (var x = 0; x < b.Width; x += sx)
            {
                var c = b.GetPixel(x, y); var at = (y * N / b.Height * N + x * N / b.Width) * 4;
                sum[at] += c.Red; sum[at + 1] += c.Green; sum[at + 2] += c.Blue; sum[at + 3]++;
            }
        var tone = new byte[N * N * 3];
        for (var i = 0; i < N * N; i++) for (var k = 0; k < 3; k++) tone[i * 3 + k] = (byte)(sum[i * 4 + k] / Math.Max(1, sum[i * 4 + 3]));
        return tone;
    }

    /// <summary>Jak bardzo różnią się dwa zdjęcia: każda plama z plamą w tym samym miejscu. Lustrzane odbicie też się liczy, bo to ta sama scena.</summary>
    public static double Far(byte[] a, byte[] b)
    {
        double same = 0, flip = 0;
        for (var y = 0; y < N; y++) for (var x = 0; x < N; x++) { var i = (y * N + x) * 3; same += Spot(a, i, b, i); flip += Spot(a, i, b, (y * N + N - 1 - x) * 3); }
        return Math.Sqrt(Math.Min(same, flip * 1.1) / (N * N));
        // Oko mocniej widzi różnicę barwy niż jasności.
        static double Spot(byte[] a, int i, byte[] b, int j)
        {
            double r = a[i] - b[j], g = a[i + 1] - b[j + 1], u = a[i + 2] - b[j + 2], light = (r + g + u) / 3;
            return light * light + 1.6 * ((r - light) * (r - light) + (g - light) * (g - light) + (u - light) * (u - light));
        }
    }

    void Tell() { Interlocked.Exchange(ref _told, Environment.TickCount64); Changed?.Invoke(); if (Volatile.Read(ref _fresh) > 400) Save(); }

    public void Save()
    {
        if (Interlocked.Exchange(ref _fresh, 0) == 0) return;
        try { SafeFile.Write(_file, JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, byte[]>(_all))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* to tylko ułatwienie, policzy się znowu */ }
    }

    /// <summary>Rozmyty zarys: 6 na 6 punktów, które rozciągnięte dają miękkie plamy.</summary>
    public Bitmap? Blur(MediaItem i)
    {
        if (_blurs.TryGetValue(Id(i), out var b)) return b;
        if (Of(i) is not { } t) return null;
        var px = new byte[N * N * 4]; for (var k = 0; k < N * N; k++) { px[k * 4] = t[k * 3 + 2]; px[k * 4 + 1] = t[k * 3 + 1]; px[k * 4 + 2] = t[k * 3]; px[k * 4 + 3] = 255; }
        unsafe { fixed (byte* p = px) return _blurs[Id(i)] = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Opaque, (nint)p, new PixelSize(N, N), new Vector(96, 96), N * 4); }
    }

    /// <summary>Trzy główne kolory grupy zdjęć, od najjaśniejszego, z udziałem każdego. Średnia dałaby wszędzie tę samą szarość.</summary>
    public static (Color C, double Part)[] Lead(IEnumerable<byte[]> tones)
    {
        var all = tones.SelectMany(t => t.Chunk(3).Select(c => (R: (double)c[0], G: (double)c[1], B: (double)c[2]))).OrderByDescending(Light).ToArray();
        if (all.Length == 0) return [];
        var mid = new[] { all[all.Length / 10], all[all.Length / 2], all[all.Length * 9 / 10] }; var many = new int[3];
        for (var round = 0; round < 6; round++)
        {
            var sum = new (double R, double G, double B)[3]; many = new int[3];
            foreach (var c in all)
            {
                var k = Enumerable.Range(0, 3).MinBy(i => Sq(mid[i].R - c.R) + Sq(mid[i].G - c.G) + Sq(mid[i].B - c.B));
                sum[k] = (sum[k].R + c.R, sum[k].G + c.G, sum[k].B + c.B); many[k]++;
            }
            for (var i = 0; i < 3; i++) if (many[i] > 0) mid[i] = (sum[i].R / many[i], sum[i].G / many[i], sum[i].B / many[i]);
        }
        return [.. Enumerable.Range(0, 3).Where(i => many[i] > 0).OrderByDescending(i => Light(mid[i])).Select(i => (Vivid(mid[i]), (double)many[i] / all.Length))];
        static double Light((double R, double G, double B) c) => c.R * .3 + c.G * .59 + c.B * .11;
        static double Sq(double v) => v * v;
    }

    static Color Vivid((double R, double G, double B) c)
    {
        var h = Color.FromRgb((byte)c.R, (byte)c.G, (byte)c.B).ToHsl();
        return new HslColor(1, h.H, Math.Min(1, h.S * 1.35), Math.Clamp(h.L, .16, .84)).ToRgb();
    }
}
