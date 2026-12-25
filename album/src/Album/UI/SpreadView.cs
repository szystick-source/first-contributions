using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Album.UI;

/// <summary>Otwarty album: dwie kartki, okładka pod nimi i zakładki lat na brzegach.</summary>
public sealed class SpreadView : Canvas
{
    const double M = 104, T = 18;
    readonly UserData _user; readonly Pictures _pictures; readonly Action<MediaItem> _open;
    IReadOnlyList<AlbumPage> _pages = [];
    readonly Canvas _tabs = new() { Width = 2 * (M + Paginator.PageW), Height = Paginator.PageH + 2 * T };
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
        Width = _tabs.Width; Height = _tabs.Height;
        _cover = new Painted(DrawCover) { Width = Width, Height = Height, IsHitTestVisible = false };
        Children.Add(_tabs); Children.Add(_cover); Focusable = true;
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

    void After() { BuildTabs(); _cover.InvalidateVisual(); Prefetch(); Moved?.Invoke(); }

    /// <summary>W ruchu zdjęcia idą szybszym filtrem; po ułożeniu kartki wraca pełna jakość.</summary>
    void Quick(bool on)
    {
        foreach (var l in _layers.OfType<PageView>()) foreach (var card in l.Children.OfType<PhotoCard>()) foreach (var f in card.Children.OfType<PhotoFace>()) f.Quick = on;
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

    void BuildTabs()
    {
        _tabs.Children.Clear();
        var years = _pages.Select((p, i) => (p.Year, i)).GroupBy(x => x.Year).Select(g => (Year: g.Key, Spread: g.First().i / 2)).ToList();
        if (years.Count == 0) return;
        var here = (RightPage ?? LeftPage)?.Year ?? 0;
        var step = Math.Min(58, (Paginator.PageH - 60) / years.Count);
        for (var n = 0; n < years.Count; n++)
        {
            var (year, spread) = years[n];
            // Minione lata leżą już przewrócone po lewej, przyszłe czekają po prawej.
            var left = spread <= _spread;
            var month = (year * 5 + 1) % 12 + 1; // każdy rok ma własny karton zakładki
            var tab = new YearTab(year, year == here ? (RightPage ?? LeftPage)!.Month : month, year == here, left, Math.Max(20, step - 6));
            tab.Chosen += () => GoTo(spread);
            SetLeft(tab, left ? M - 4 - tab.Width : M + 2 * Paginator.PageW + 4);
            SetTop(tab, T + 30 + n * step);
            _tabs.Children.Add(tab);
        }
    }

    void DrawCover(DrawingContext c)
    {
        double w = 2 * Paginator.PageW, h = Paginator.PageH;
        c.DrawRectangle(Look.Brush(Color.FromArgb(46, 20, 30, 40)), null, new Rect(M - 8, T - 4, w + 20, h + 20), 9, 9);
        c.DrawRectangle(Look.Brush(Look.Cover), null, new Rect(M - 11, T - 9, w + 22, h + 18), 6, 6);
        // Grubość pliku kartek po obu stronach pokazuje, jak daleko w albumie jesteś.
        double done = SpreadCount < 2 ? 0 : (double)_spread / (SpreadCount - 1);
        int total = Math.Min(8, SpreadCount), l = (int)Math.Round(done * total), rr = total - l;
        for (var i = l; i > 0; i--) Sheet(M - i, i);
        for (var i = rr; i > 0; i--) Sheet(M + i, i);
        void Sheet(double x, int i) => c.FillRectangle(Look.Brush(Look.Paper((i * 5) % 12 + 1)), new Rect(x, T, w, h));
    }
}

public sealed class YearTab : Control
{
    readonly int _year, _month; readonly bool _here, _left;
    public event Action? Chosen;
    public YearTab(int year, int month, bool here, bool left, double height)
    {
        _year = year; _month = month; _here = here; _left = left; Width = here ? 92 : 80; Height = height;
        Focusable = true; Cursor = new Cursor(StandardCursorType.Hand);
        AutomationProperties.SetName(this, $"Rok {year}");
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { e.Handled = true; Chosen?.Invoke(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Chosen?.Invoke(); } }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e) { base.OnPropertyChanged(e); if (e.Property == IsPointerOverProperty || e.Property == IsFocusedProperty) InvalidateVisual(); }
    public override void Render(DrawingContext c)
    {
        var r = new RoundedRect(new Rect(Bounds.Size), _left ? 7 : 0, _left ? 0 : 7, _left ? 0 : 7, _left ? 7 : 0);
        var paper = IsPointerOver && !_here ? Look.Mix(Look.Paper(_month), Colors.White, .15) : Look.Paper(_month);
        c.DrawRectangle(Look.Brush(paper), IsFocused ? new Pen(Look.Brush(Look.TableInk), 2) : null, r);
        var t = new FormattedText(_year.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Look.Hand, weight: _here ? FontWeight.Bold : FontWeight.Normal), Math.Min(_here ? 27 : 23, Height * .72), Look.Brush(Look.Ink(_month)));
        c.DrawText(t, new Point(_left ? 9 : Bounds.Width - 9 - t.Width, (Bounds.Height - t.Height) / 2 + 2));
    }
}

public static class Motion
{
    /// <summary>Szanuje ustawienie Windows „Efekty animacji”.</summary>
    public static bool Allowed
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return true;
            var on = 1;
            return !SystemParametersInfoW(0x1042, 0, ref on, 0) || on != 0;
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint action, uint p, ref int v, uint f);
}
