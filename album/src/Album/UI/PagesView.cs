using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Album.UI;

/// <summary>Jedna strona zdjęć, wielka jak okno. Sąsiednie wjeżdżają z boku: strzałką, kółkiem, klawiszem albo ręką.</summary>
public sealed class PagesView : Panel
{
    readonly UserData _user; readonly Pictures _pictures; readonly Action<MediaItem> _open;
    IReadOnlyList<AlbumPage> _pages = []; int _at; PageView? _now;

    public event Action? Moved, Settled, FavoriteChanged;
    public int At => _at;
    public int Count => _pages.Count;
    public AlbumPage? Page => _pages.ElementAtOrDefault(_at);
    public IReadOnlyList<AlbumPage> Pages => _pages;
    /// <summary>Najdłuższa przerwa między klatkami ostatniego ruchu, w milisekundach.</summary>
    public double LastWorstFrame { get; private set; }

    public PagesView(UserData user, Pictures pictures, Action<MediaItem> open)
    {
        _user = user; _pictures = pictures; _open = open; Focusable = true; Background = Brushes.Transparent;
        AddHandler(PointerPressedEvent, OnPress, RoutingStrategies.Tunnel); AddHandler(PointerMovedEvent, OnMove, RoutingStrategies.Tunnel); AddHandler(PointerReleasedEvent, OnRelease, RoutingStrategies.Tunnel);
        PointerCaptureLost += (_, _) => { _press = null; if (_dragging) { _dragging = false; Home(); } };
    }

    public void SetPages(IReadOnlyList<AlbumPage> pages, int at) { _pages = pages; Show(Math.Clamp(at, 0, Math.Max(0, pages.Count - 1))); }
    public int PageOf(MediaItem item) { for (var i = 0; i < _pages.Count; i++) if (_pages[i].Photos.Any(p => p.Item.Key == item.Key)) return i; return -1; }
    public int PageOf(int year, int? month) { for (var i = 0; i < _pages.Count; i++) if (_pages[i].Year == year && (month is null || _pages[i].Month == month)) return i; return -1; }

    /// <summary>Pomiar płynności do testów: ALBUM_POMIAR=ścieżka pliku.</summary>
    public static void Measure(string line) { if (Environment.GetEnvironmentVariable("ALBUM_POMIAR") is { Length: > 0 } f) File.AppendAllText(f, line + "\n"); }

    PageView Put(int i) { var v = new PageView(_pages[i], _user, _pictures, _open, () => FavoriteChanged?.Invoke()); Children.Add(v); return v; }

    void Show(int at)
    {
        _slide?.Stop(); _slide = null; Children.Clear(); _next = null; _shift = 0; _at = at; _now = _pages.Count == 0 ? null : Put(at);
        After(); Settled?.Invoke();
    }

    void After() { Prefetch(); Moved?.Invoke(); }

    /// <summary>Zdjęcia po kolei wskakują na miejsca.</summary>
    public void Arrive() { var n = 0; foreach (var card in _now?.Cards ?? []) card.Arrive(35 * n++); }
    public PhotoCard? CardOf(MediaItem i) => _now?.Cards.FirstOrDefault(c => c.Item.Key == i.Key);

    void Prefetch()
    {
        // Od najdalszych do obecnych: ostatnie zgłoszone wczytuje się pierwsze.
        foreach (var s in new[] { -2, 2, -1, 1, 0 })
            if (_pages.ElementAtOrDefault(_at + s) is { } p) foreach (var x in p.Photos) if (!x.Item.Broken) _ = _pictures.Get(x.Item);
    }

    // ---------- przesuwanie ----------

    PageView? _next; int _side; double _shift; Anim? _slide;
    double Step => Bounds.Width + 48;

    void Place(double shift)
    {
        _shift = shift; Move(_now, shift); Move(_next, shift + _side * Step);
        static void Move(PageView? v, double x) { if (v is null) return; v.Shift.X = x; }
    }

    /// <summary>Stawia obok stronę, do której zaraz pojedziemy.</summary>
    bool Bring(int to, int side)
    {
        if (_next is not null && _side == side && _next.Page == _pages.ElementAtOrDefault(to)) return true;
        if (_next is not null) { Children.Remove(_next); _next = null; }
        if (to < 0 || to >= _pages.Count) return false;
        _side = side; _next = Put(to); Quick(true); Pictures.Quiet(); return true;
    }

    void Quick(bool on) { foreach (var v in Children.OfType<PageView>()) foreach (var c in v.Cards) c.Face.Quick = on; }

    /// <summary>Kolejne naciśnięcie w trakcie ruchu nie czeka: jedziemy dalej od razu.</summary>
    public void GoTo(int to, bool animate = true)
    {
        to = Math.Clamp(to, 0, Math.Max(0, Count - 1)); if (to == _at) return;
        if (!animate || !Motion.Allowed || TopLevel.GetTopLevel(this) is null || Bounds.Width < 10) { Show(to); return; }
        if (_slide is not null) Finish();
        if (Bring(to, Math.Sign(to - _at))) Glide(to, 420);
    }

    void Glide(int to, double ms)
    {
        _slide?.Stop(); double from = _shift, end = -_side * Step; _at = to; After();
        var clock = System.Diagnostics.Stopwatch.StartNew(); double last = -1, worst = 0; var frames = 0;
        _slide = Anim.Run(this, ms, t =>
        {
            var now = clock.Elapsed.TotalMilliseconds; if (last >= 0) worst = Math.Max(worst, now - last); last = now; frames++;
            Place(from + (end - from) * t);
        }, () => { LastWorstFrame = worst; Measure($"strona: {frames} klatek, najdłuższa przerwa {worst:0} ms"); Finish(); Settled?.Invoke(); }, Anim.Slow);
    }

    void Finish()
    {
        _slide?.Stop(); _slide = null;
        if (_next is not null && _next.Page == Page) { Children.Remove(_now!); _now = _next; _next = null; } else if (_next is not null) { Children.Remove(_next); _next = null; }
        Place(0); Quick(false);
    }

    /// <summary>Za krótki ruch ręki: strona wraca.</summary>
    void Home() { double from = _shift; _slide?.Stop(); _slide = Anim.Run(this, 320, t => Place(from * (1 - t)), Finish, Anim.Slow); }

    // ---------- ręką ----------

    Point? _press; double _lastX, _speed; long _lastTime; bool _dragging;

    void OnPress(object? o, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || (e.Source as Visual)?.FindAncestorOfType<CaptionBox>(true) is not null) return;
        if (_slide is not null) Finish();
        _press = e.GetPosition(this); _lastX = _press.Value.X; _dragging = false; _lastTime = Environment.TickCount64; _speed = 0;
    }

    void OnMove(object? o, PointerEventArgs e)
    {
        if (_press is not { } from) return;
        var at = e.GetPosition(this); var dx = at.X - from.X;
        if (!_dragging)
        {
            if (Math.Abs(dx) < 10 || Math.Abs(dx) < Math.Abs(at.Y - from.Y)) return;
            _dragging = true; e.Pointer.Capture(this); // od teraz to przesuwanie, nie otwieranie zdjęcia
        }
        var now = Environment.TickCount64; if (now > _lastTime) { _speed = _speed * .5 + (at.X - _lastX) / (now - _lastTime) * .5; _lastTime = now; _lastX = at.X; }
        var side = dx < 0 ? 1 : -1; Place(Bring(_at + side, side) ? dx : dx * .22); // za ostatnią stroną opór jak na gumce
    }

    void OnRelease(object? o, PointerEventArgs e)
    {
        _press = null; if (!_dragging) return;
        _dragging = false; e.Pointer.Capture(null); e.Handled = true;
        var push = -_side * _speed;
        if (_next is not null && (push > .35 || Math.Abs(_shift) > Bounds.Width * .28 && push > -.35)) Glide(_at + _side, 340); else Home();
    }
}

/// <summary>Zdjęcia jednej strony.</summary>
public sealed class PageView : Canvas
{
    public AlbumPage Page { get; }
    public TranslateTransform Shift { get; } = new();
    public IEnumerable<PhotoCard> Cards => Children.OfType<PhotoCard>();

    public PageView(AlbumPage page, UserData user, Pictures pictures, Action<MediaItem> open, Action favoriteChanged)
    {
        Page = page; Width = page.W; Height = page.H; RenderTransform = Shift;
        foreach (var p in page.Photos) Children.Add(new PhotoCard(p, user, pictures, open, favoriteChanged));
    }
}
