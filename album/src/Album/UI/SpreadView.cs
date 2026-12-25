using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Album.UI;

/// <summary>Otwarty album: dwie kartki, a pod nimi grubość całego pliku.</summary>
public sealed class SpreadView : Canvas
{
    public const double M = 34, T = 20;
    readonly UserData _user; readonly Pictures _pictures; readonly Action<MediaItem> _open;
    IReadOnlyList<AlbumPage> _pages = [];
    readonly List<Control> _layers = [];
    readonly Painted _cover;
    int _spread; long _flip;

    public event Action? Moved;
    public event Action? FavoriteChanged;
    public int Spread => _spread;
    public int SpreadCount => Math.Max(1, (_pages.Count + 1) / 2);
    public AlbumPage? LeftPage => _pages.ElementAtOrDefault(_spread * 2);
    public AlbumPage? RightPage => _pages.ElementAtOrDefault(_spread * 2 + 1);
    public IReadOnlyList<AlbumPage> Pages => _pages;
    /// <summary>Najdłuższa przerwa między klatkami ostatniego przewracania, w milisekundach.</summary>
    public double LastFlipWorstFrame { get; private set; }

    public SpreadView(UserData user, Pictures pictures, Action<MediaItem> open)
    {
        _user = user; _pictures = pictures; _open = open;
        Width = 2 * (M + Paginator.PageW); Height = Paginator.PageH + 2 * T;
        _cover = new Painted(DrawCover) { Width = Width, Height = Height, IsHitTestVisible = false };
        Children.Add(_cover); Focusable = true;
    }

    public void SetPages(IReadOnlyList<AlbumPage> pages, int spread) { _pages = pages; Show(Math.Clamp(spread, 0, SpreadCount - 1)); }

    public int SpreadOf(MediaItem item)
    {
        for (var i = 0; i < _pages.Count; i++) if (_pages[i].Photos.Any(p => p.Item.Key == item.Key)) return i / 2;
        return -1;
    }

    public int SpreadOf(int year, int? month)
    {
        for (var i = 0; i < _pages.Count; i++) if (_pages[i].Year == year && (month is null || _pages[i].Month == month)) return i / 2;
        return -1;
    }

    PageView Page(int index, bool left) => new(_pages.ElementAtOrDefault(index), left, _user, _pictures, _open, () => FavoriteChanged?.Invoke());

    void Put(Control c, bool left, int z)
    {
        SetLeft(c, left ? M : M + Paginator.PageW); SetTop(c, T); c.ZIndex = z;
        Children.Add(c); _layers.Add(c);
    }

    /// <summary>Pomiar płynności do testów: ALBUM_POMIAR=ścieżka pliku.</summary>
    public static void Measure(string line) { if (Environment.GetEnvironmentVariable("ALBUM_POMIAR") is { Length: > 0 } f) File.AppendAllText(f, line + "\n"); }

    void Clear() { foreach (var l in _layers) Children.Remove(l); _layers.Clear(); }

    void Show(int spread)
    {
        _flip++;
        _spread = spread;
        Clear();
        Put(Page(spread * 2, true), true, 1); Put(Page(spread * 2 + 1, false), false, 1);
        After();
    }

    void After() { _cover.InvalidateVisual(); Prefetch(); Moved?.Invoke(); }

    /// <summary>W ruchu zdjęcia idą szybszym filtrem; po ułożeniu kartki wraca pełna jakość.</summary>
    void Quick(bool on)
    {
        foreach (var l in _layers.OfType<PageView>()) foreach (var card in l.Cards) card.Face.Quick = on;
    }

    void Prefetch()
    {
        // Od najdalszych do obecnych: ostatnie zgłoszone wczytuje się pierwsze.
        foreach (var s in new[] { -2, 2, -1, 1, 0 })
            for (var i = 0; i < 2; i++)
                if (_pages.ElementAtOrDefault((_spread + s) * 2 + i) is { } p)
                    foreach (var x in p.Photos) if (!x.Item.Broken) _ = _pictures.Get(x.Item);
    }

    /// <summary>Przewróć do podanego rozłożenia. Kolejne naciśnięcie w trakcie nie czeka, tylko od razu leci dalej.</summary>
    public void GoTo(int spread, bool animate = true)
    {
        spread = Math.Clamp(spread, 0, SpreadCount - 1);
        if (spread == _spread) return;
        if (!animate || !Motion.Allowed || TopLevel.GetTopLevel(this) is not { } top) { Show(spread); return; }

        var forward = spread > _spread; var old = _spread;
        var id = ++_flip;
        _spread = spread;
        Clear();
        // Pod spodem leżą kartki, które widać przez cały ruch; nad nimi obraca się jedna: przód, a za połową tył.
        Put(Page(forward ? old * 2 : spread * 2, true), true, 1);
        Put(Page(forward ? spread * 2 + 1 : old * 2 + 1, false), false, 1);
        var front = Page(forward ? old * 2 + 1 : old * 2, !forward);
        var back = Page(forward ? spread * 2 : spread * 2 + 1, forward);
        Put(front, !forward, 3); Put(back, forward, 3);
        var turnFront = new Rotate3DTransform { Depth = 2600, CenterX = forward ? -Paginator.PageW / 2 : Paginator.PageW / 2 };
        var turnBack = new Rotate3DTransform { Depth = 2600, CenterX = forward ? Paginator.PageW / 2 : -Paginator.PageW / 2 };
        front.RenderTransform = turnFront; back.RenderTransform = turnBack; back.IsVisible = false;
        Quick(true); Pictures.Quiet();
        front.IsHitTestVisible = back.IsHitTestVisible = false;
        After();

        TimeSpan? start = null, last = null; double worst = 0; var frames = 0; var asked = System.Diagnostics.Stopwatch.StartNew();
        void Tick(TimeSpan now)
        {
            if (id != _flip) return;
            if (start is null) { start = now; Measure($"start {asked.ElapsedMilliseconds} ms"); }
            frames++;
            if (last is { } l) worst = Math.Max(worst, (now - l).TotalMilliseconds);
            last = now;
            var t = Math.Min(1, (now - start.Value).TotalMilliseconds / 420);
            if (t >= 1) { LastFlipWorstFrame = worst; Measure($"kartka: {frames} klatek, najdłuższa przerwa {worst:0} ms"); Settle(); return; }
            var e = t < .5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
            var angle = e * 180;
            var sign = forward ? -1 : 1;
            front.IsVisible = angle < 90; back.IsVisible = angle >= 90;
            turnFront.AngleY = sign * angle; turnBack.AngleY = sign * (angle - 180);
            top.RequestAnimationFrame(Tick);
        }
        void Settle()
        {
            Children.Remove(front); _layers.Remove(front);
            Quick(false);
            back.RenderTransform = null; back.IsVisible = true; back.IsHitTestVisible = true;
        }
        top.RequestAnimationFrame(Tick);
    }

    void DrawCover(DrawingContext c)
    {
        double w = 2 * Paginator.PageW, h = Paginator.PageH;
        c.DrawRectangle(Look.Brush(Look.Line), null, new RoundedRect(new Rect(M, T, w, h), 10), new BoxShadows(
            new BoxShadow { OffsetY = 2, Blur = 5, Color = Color.FromArgb(Look.Dark ? (byte)90 : (byte)28, 10, 20, 35) },
            [new BoxShadow { OffsetY = 14, Blur = 34, Color = Color.FromArgb(Look.Dark ? (byte)120 : (byte)44, 10, 20, 35) }]));
        // Grubość pliku kartek po obu stronach pokazuje, jak daleko w albumie jesteś.
        double done = SpreadCount < 2 ? 0 : (double)_spread / (SpreadCount - 1);
        int total = Math.Min(7, SpreadCount), l = (int)Math.Round(done * total), rr = total - l;
        for (var i = l; i > 0; i--) Sheet(M - i * 2.2, i);
        for (var i = rr; i > 0; i--) Sheet(M + i * 2.2, i);
        void Sheet(double x, int i) => c.DrawRectangle(Look.Brush(Look.Mix(Look.Page, Look.Dark ? Colors.Black : Look.Line, .25 + .09 * i)), null, new RoundedRect(new Rect(x, T + i * .8, w, h - i * 1.6), 10));
    }
}
