using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace Album.UI;

/// <summary>Otwarty album: dwie kartki, a pod nimi grubość całego pliku.</summary>
public sealed class SpreadView : Canvas
{
    public const double M = 34, T = 20;
    readonly UserData _user; readonly Pictures _pictures; readonly Action<MediaItem> _open;
    IReadOnlyList<AlbumPage> _pages = [];
    readonly Painted _cover;
    int _spread;

    public event Action? Moved;
    /// <summary>Kartka się ułożyła.</summary>
    public event Action? Settled;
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
        AddHandler(PointerPressedEvent, OnPress, RoutingStrategies.Tunnel); AddHandler(PointerMovedEvent, OnMove, RoutingStrategies.Tunnel); AddHandler(PointerReleasedEvent, OnRelease, RoutingStrategies.Tunnel);
        PointerCaptureLost += (_, _) => { _press = null; if (_dragging) { _dragging = false; if (_turn is { } t) Back(t); } };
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

    PageView Put(int index, bool left, int z)
    {
        var c = Page(index, left);
        SetLeft(c, left ? M : M + Paginator.PageW); SetTop(c, T); c.ZIndex = z;
        Children.Add(c); return c;
    }

    /// <summary>Pomiar płynności do testów: ALBUM_POMIAR=ścieżka pliku.</summary>
    public static void Measure(string line) { if (Environment.GetEnvironmentVariable("ALBUM_POMIAR") is { Length: > 0 } f) File.AppendAllText(f, line + "\n"); }

    void Show(int spread)
    {
        Land(); _spread = spread;
        if (_l is not null) Children.Remove(_l); if (_r is not null) Children.Remove(_r);
        _l = Put(spread * 2, true, 1); _r = Put(spread * 2 + 1, false, 1);
        After(); Settled?.Invoke();
    }

    void After() { _cover.InvalidateVisual(); Prefetch(); Moved?.Invoke(); }

    /// <summary>Zdjęcia po kolei wskakują na kartki.</summary>
    public void Arrive()
    {
        var n = 0;
        foreach (var page in new[] { _l, _r }) foreach (var card in page?.Cards ?? []) card.Arrive(60 * n++);
    }

    public PhotoCard? CardOf(MediaItem i) => new[] { _l, _r }.SelectMany(p => p?.Cards ?? []).FirstOrDefault(c => c.Item.Key == i.Key);

    void Prefetch()
    {
        // Od najdalszych do obecnych: ostatnie zgłoszone wczytuje się pierwsze.
        foreach (var s in new[] { -2, 2, -1, 1, 0 })
            for (var i = 0; i < 2; i++)
                if (_pages.ElementAtOrDefault((_spread + s) * 2 + i) is { } p)
                    foreach (var x in p.Photos) if (!x.Item.Broken) _ = _pictures.Get(x.Item);
    }

    // ---------- przewracanie ----------

    /// <summary>Trwający ruch: skąd, dokąd, kartki w powietrzu i strony czekające pod spodem.</summary>
    sealed class Turn
    {
        public required int From, To; public required List<Sheet> Sheets; public required Curl View;
        public required PageView NewL, NewR; public Anim? Moving; public bool Peek;
        public bool Forward => To > From;
        public double Done { get => Forward ? Sheets[0].P : 1 - Sheets[^1].P; }
    }
    Turn? _turn; PageView? _l, _r;

    /// <summary>Podnosi kartkę, ale jeszcze jej nie puszcza: dalej prowadzi ją animacja albo ręka.</summary>
    Turn? Lift(int to)
    {
        Land();
        if (to == _spread || to < 0 || to >= SpreadCount || _l is null || _r is null || TopLevel.GetTopLevel(this) is not { } top) return null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var forward = to > _spread;
        PageView nl = Put(to * 2, true, 0), nr = Put(to * 2 + 1, false, 0);
        UpdateLayout();
        var scale = Math.Clamp((this.TransformToVisual(top)?.M11 ?? 1) * top.RenderScaling, .5, 2);
        var many = Math.Min(4, Math.Abs(to - _spread)); // daleki skok: kilka kartek jedna za drugą
        var sheets = Enumerable.Range(0, many).Select(_ => new Sheet { P = forward ? 0 : 1 }).ToList();
        sheets[0].Front = Curl.Snap(forward ? _r : nr, scale); sheets[^1].Back = Curl.Snap(forward ? nl : _l, scale);
        // Kartki po drodze też mają zdjęcia, tylko w mniejszej rozdzielczości: migają zbyt szybko, żeby to zobaczyć.
        for (var i = 1; i < many; i++)
        {
            var between = Math.Min(_spread, to) + i * Math.Abs(to - _spread) / many;
            PageView a = Put(between * 2, true, 0), b = Put(between * 2 + 1, false, 0); a.UpdateLayout(); UpdateLayout();
            sheets[i - 1].Back = Curl.Snap(a, .4); sheets[i].Front = Curl.Snap(b, .4); Children.Remove(a); Children.Remove(b);
        }
        var view = new Curl(sheets) { Left = Curl.Snap(forward ? _l : nl, scale), Right = Curl.Snap(forward ? nr : _r, scale), ZIndex = 4 };
        _l.IsVisible = _r.IsVisible = nl.IsVisible = nr.IsVisible = false;
        SetLeft(view, M); SetTop(view, T); Children.Add(view);
        Pictures.Quiet(); Measure($"start {clock.ElapsedMilliseconds} ms");
        return _turn = new Turn { From = _spread, To = to, Sheets = sheets, View = view, NewL = nl, NewR = nr };
    }

    /// <summary>Kończy ruch od razu: kartka leży tam, dokąd leciała, a niedokończona wraca.</summary>
    void Land()
    {
        if (_turn is not { } t) return;
        _turn = null; t.Moving?.Stop(); Children.Remove(t.View);
        if (_spread == t.To) { Children.Remove(_l!); Children.Remove(_r!); _l = t.NewL; _r = t.NewR; _l.ZIndex = _r.ZIndex = 1; }
        else { Children.Remove(t.NewL); Children.Remove(t.NewR); }
        _l!.IsVisible = _r!.IsVisible = true;
    }

    /// <summary>Przewróć do podanego rozłożenia. Kolejne naciśnięcie w trakcie nie czeka, tylko od razu leci dalej.</summary>
    public void GoTo(int spread, bool animate = true)
    {
        spread = Math.Clamp(spread, 0, SpreadCount - 1);
        if (spread == _spread) return;
        if (!animate || !Motion.Allowed || TopLevel.GetTopLevel(this) is null) { Show(spread); return; }
        var hurry = _turn is { Peek: false };
        var t = _turn is { Peek: true } p && p.To == spread ? p : Lift(spread);
        if (t is null) { Show(spread); return; }
        Fly(t, hurry ? 330 : 640);
    }

    void Fly(Turn t, double ms)
    {
        t.Moving?.Stop(); t.Peek = false; _spread = t.To; After();
        var from = t.Sheets.Select(s => (s.P, s.Slant)).ToArray(); var n = t.Sheets.Count; var gap = n > 1 ? .16 : 0;
        var end = t.Forward ? 1 : 0; var span = 1 - gap * (n - 1);
        var clock = System.Diagnostics.Stopwatch.StartNew(); double last = -1, worst = 0; var frames = 0;
        t.Moving = Anim.Run(this, ms * (1 + gap * (n - 1) * 1.6), k =>
        {
            var now = clock.Elapsed.TotalMilliseconds; if (last >= 0) worst = Math.Max(worst, now - last); last = now; frames++;
            for (var i = 0; i < n; i++)
            {
                var late = t.Forward ? i : n - 1 - i; var e = Anim.InOut(Math.Clamp((k - gap * late) / span, 0, 1));
                t.Sheets[i].P = from[i].P + (end - from[i].P) * e;
                t.Sheets[i].Slant = from[i].Slant * (1 - e) + (t.Forward ? .16 : -.16) * Math.Sin(Math.PI * e);
            }
            t.View.InvalidateVisual();
        }, () => { LastFlipWorstFrame = worst; Measure($"kartka: {frames} klatek, najdłuższa przerwa {worst:0} ms"); if (_turn == t) { Land(); Settled?.Invoke(); } }, x => x);
    }

    /// <summary>Kursor przy strzałce: róg kartki unosi się i pokazuje, co jest dalej.</summary>
    public void Peek(int by)
    {
        if (!Motion.Allowed || _turn is not null) return;
        if (Lift(_spread + by) is not { } t) return;
        t.Peek = true; double end = by > 0 ? .13 : .87, start = by > 0 ? 0 : 1;
        t.Moving = Anim.Run(this, 380, k => { t.Sheets[0].P = start + (end - start) * k; t.Sheets[0].Slant = (by > 0 ? .22 : -.22) * k; t.View.InvalidateVisual(); });
    }
    public void EndPeek() { if (_turn is { Peek: true } t) Back(t); }

    void Back(Turn t)
    {
        t.Moving?.Stop(); t.Peek = true; double p = t.Sheets[0].P, s = t.Sheets[0].Slant, end = t.Forward ? 0 : 1;
        t.Moving = Anim.Run(this, 300, k => { t.Sheets[0].P = p + (end - p) * k; t.Sheets[0].Slant = s * (1 - k); t.View.InvalidateVisual(); }, () => { if (_turn == t) Land(); });
    }

    // ---------- ręką ----------

    Point? _press; Point _lastAt; long _lastTime; double _speed; bool _dragging;

    void OnPress(object? o, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || (e.Source as Visual)?.FindAncestorOfType<CaptionBox>(true) is not null) return;
        _press = _lastAt = e.GetPosition(this); _dragging = false; _lastTime = Environment.TickCount64; _speed = 0;
    }

    void OnMove(object? o, PointerEventArgs e)
    {
        if (_press is not { } from) return;
        var at = e.GetPosition(this); var dx = at.X - from.X;
        if (!_dragging)
        {
            if (Math.Abs(dx) < 12 || Math.Abs(dx) < Math.Abs(at.Y - from.Y)) return;
            if (Lift(_spread + (dx < 0 ? 1 : -1)) is null) { _press = null; return; }
            _dragging = true; e.Pointer.Capture(this); // od teraz to przewracanie, nie otwieranie zdjęcia
        }
        if (_turn is not { } t) { _press = null; return; }
        var now = Environment.TickCount64; if (now > _lastTime) { _speed = _speed * .5 + (at.X - _lastAt.X) / (now - _lastTime) * .5; _lastTime = now; _lastAt = at; }
        // Brzeg kartki idzie dokładnie za ręką.
        var way = Math.Clamp((t.Forward ? -dx : dx) / Paginator.PageW, 0, 2); var p = Math.Acos(1 - way) / Math.PI;
        t.Sheets[0].P = t.Forward ? p : 1 - p;
        t.Sheets[0].Slant = Math.Clamp((at.Y / Height - .5) * .3, -.13, .13) * (t.Forward ? 1 : -1); t.View.InvalidateVisual();
    }

    void OnRelease(object? o, PointerEventArgs e)
    {
        _press = null; if (!_dragging) return;
        _dragging = false; e.Pointer.Capture(null); e.Handled = true;
        if (_turn is not { } t) return;
        var push = t.Forward ? -_speed : _speed;
        if (push > .35 || t.Done > .36 && push > -.35) Fly(t, 460 * (1 - t.Done * .5)); else Back(t);
    }

    RenderTargetBitmap? _coverPic; (int, int, bool, double) _coverFor;

    /// <summary>Cienie pod albumem liczą się raz na rozłożenie, nie w każdej klatce.</summary>
    void DrawCover(DrawingContext c)
    {
        // Grubość pliku kartek po obu stronach pokazuje, jak daleko w albumie jesteś.
        double done = SpreadCount < 2 ? 0 : (double)_spread / (SpreadCount - 1); int total = Math.Min(7, SpreadCount), l = (int)Math.Round(done * total);
        var scale = TopLevel.GetTopLevel(this) is { } top ? Math.Clamp((this.TransformToVisual(top)?.M11 ?? 1) * top.RenderScaling, .5, 2) : 1;
        const double pad = 60; var size = new Size(Width + 2 * pad, Height + 2 * pad);
        if (_coverPic is null || _coverFor != (l, total, Look.Dark, scale))
        {
            _coverFor = (l, total, Look.Dark, scale);
            _coverPic = new RenderTargetBitmap(new PixelSize((int)(size.Width * scale), (int)(size.Height * scale)), new Vector(96 * scale, 96 * scale));
            using var d = _coverPic.CreateDrawingContext(); using (d.PushTransform(Matrix.CreateTranslation(pad, pad))) Cover(d, l, total - l);
        }
        c.DrawImage(_coverPic, new Rect(_coverPic.Size), new Rect(new Point(-pad, -pad), size));
    }

    static void Cover(DrawingContext c, int l, int rr)
    {
        double w = 2 * Paginator.PageW, h = Paginator.PageH;
        c.DrawRectangle(Look.Brush(Look.Line), null, new RoundedRect(new Rect(M, T, w, h), 10), new BoxShadows(
            new BoxShadow { OffsetY = 2, Blur = 5, Color = Color.FromArgb(Look.Dark ? (byte)90 : (byte)28, 10, 20, 35) },
            [new BoxShadow { OffsetY = 14, Blur = 34, Color = Color.FromArgb(Look.Dark ? (byte)120 : (byte)44, 10, 20, 35) }]));
        for (var i = l; i > 0; i--) Sheet(M - i * 2.2, i);
        for (var i = rr; i > 0; i--) Sheet(M + i * 2.2, i);
        void Sheet(double x, int i) => c.DrawRectangle(Look.Brush(Look.Mix(Look.Page, Look.Dark ? Colors.Black : Look.Line, .25 + .09 * i)), null, new RoundedRect(new Rect(x, T + i * .8, w, h - i * 1.6), 10));
    }
}
