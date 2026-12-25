using Album.Core;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Album.UI;

/// <summary>Oś czasu pod albumem: jedna kreska to jedno rozłożenie. Klik albo przeciągnięcie przenosi w dowolne miejsce.</summary>
public sealed class Timeline : Control
{
    const double BarH = 28, Grow = 14, YearGap = 12, Base = 48;
    IReadOnlyList<AlbumPage> _pages = [];
    double[] _x = [], _tall = [];
    double _cell; int _at, _over = -1; double _mark; bool _down, _moving; Anim? _go;
    public event Action<int>? Chosen;
    /// <summary>Nad którym rozłożeniem jest kursor (-1: nad żadnym) i gdzie ono stoi.</summary>
    public event Action<int, double>? Hovered;
    public int Count => _x.Length;

    readonly Media.Tones? _tones; IBrush?[] _bars = [];
    public Timeline(Media.Tones? tones = null) { _tones = tones; Height = 76; Focusable = true; Cursor = new Cursor(StandardCursorType.Hand); AutomationProperties.SetName(this, "Oś czasu"); }

    public void SetPages(IReadOnlyList<AlbumPage> pages) { _pages = pages; _bars = new IBrush?[(pages.Count + 1) / 2]; Lay(); }
    /// <summary>Doszły kolory: kreski, które ich nie miały, dostają je teraz.</summary>
    public void Recolour() { Array.Clear(_bars); InvalidateVisual(); }
    AlbumPage First(int s) => _pages[s * 2];

    public void Place(int spread)
    {
        _at = spread; if (spread >= _x.Length) return;
        double from = _mark, to = _x[spread];
        if (from == 0) { _mark = to; Wake(); return; }
        _go?.Stop(); _go = Anim.Run(this, 520, t => { _mark = from + (to - from) * t; InvalidateVisual(); }, null, Anim.InOut); Wake();
    }

    void Lay()
    {
        var n = _pages.Count == 0 ? 0 : (_pages.Count + 1) / 2;
        _x = new double[n]; if (_tall.Length != n) _tall = new double[n];
        if (n == 0 || Bounds.Width < 10) { InvalidateVisual(); return; }
        var gaps = 0; for (var i = 1; i < n; i++) if (First(i).Year != First(i - 1).Year) gaps++;
        _cell = Math.Min(30, (Bounds.Width - gaps * YearGap - 8) / n);
        var x = (Bounds.Width - _cell * n - gaps * YearGap) / 2;
        for (var i = 0; i < n; i++) { if (i > 0 && First(i).Year != First(i - 1).Year) x += YearGap; _x[i] = x + _cell / 2; x += _cell; }
        _go?.Stop(); if (_at < n) _mark = _x[_at];
        InvalidateVisual();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e) { base.OnSizeChanged(e); Lay(); }

    public int Near(double x)
    {
        if (_x.Length == 0) return -1;
        var i = Array.BinarySearch(_x, x); if (i >= 0) return i;
        i = ~i; if (i == 0) return 0; if (i == _x.Length) return i - 1;
        return x - _x[i - 1] < _x[i] - x ? i - 1 : i;
    }

    void Over(PointerEventArgs e) { _over = Near(e.GetPosition(this).X); Hovered?.Invoke(_over, _over < 0 ? 0 : _x[_over]); Wake(); }
    protected override void OnPointerMoved(PointerEventArgs e) => Over(e);
    protected override void OnPointerExited(PointerEventArgs e) { if (_down) return; _over = -1; Hovered?.Invoke(-1, 0); Wake(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { e.Pointer.Capture(this); _down = true; Over(e); e.Handled = true; }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (!_down) return;
        _down = false; e.Pointer.Capture(null); var to = Near(e.GetPosition(this).X);
        if (!new Rect(Bounds.Size).Contains(e.GetPosition(this))) { _over = -1; Hovered?.Invoke(-1, 0); Wake(); }
        if (to >= 0) Chosen?.Invoke(to);
    }

    /// <summary>Kreski pod kursorem rosną i opadają same, dopóki się nie ułożą.</summary>
    void Wake()
    {
        if (_moving || TopLevel.GetTopLevel(this) is not { } top) { InvalidateVisual(); return; }
        _moving = true;
        void Tick(TimeSpan _)
        {
            var rest = true;
            for (var i = 0; i < _tall.Length; i++)
            {
                var want = i == _at ? .55 : 0.0;
                if (_over >= 0) { var d = (_x[i] - _x[_over]) / Math.Max(26, _cell * 1.6); want = Math.Max(want, Math.Exp(-d * d)); }
                var step = (want - _tall[i]) * (Motion.Allowed ? .28 : 1);
                if (Math.Abs(step) > .004) { _tall[i] += step; rest = false; } else _tall[i] = want;
            }
            InvalidateVisual();
            if (rest) { _moving = false; } else top.RequestAnimationFrame(Tick);
        }
        top.RequestAnimationFrame(Tick);
    }

    /// <summary>Kreska ma kolory zdjęć z tych kartek, więc zimę, morze i wieczory widać z daleka.</summary>
    IBrush Bar(int spread)
    {
        if (spread < _bars.Length && _bars[spread] is { } ready) return ready;
        var photos = _pages[spread * 2].Photos.Concat(spread * 2 + 1 < _pages.Count ? _pages[spread * 2 + 1].Photos : []);
        var main = _tones is null ? [] : Media.Tones.Lead(photos.Select(p => _tones.Of(p.Item)).OfType<byte[]>());
        if (main.Length == 0) return Look.Brush(Look.Line);
        var stops = new List<Avalonia.Media.Immutable.ImmutableGradientStop>(); double at = 0;
        foreach (var (c, part) in main) { stops.Add(new(at + part * .22, c)); stops.Add(new(at + part * .78, c)); at += part; }
        return _bars[spread] = new Avalonia.Media.Immutable.ImmutableLinearGradientBrush(stops, 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative));
    }

    public override void Render(DrawingContext c)
    {
        c.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_x.Length == 0) return;
        var w = Math.Max(1.2, _cell - Math.Min(4, _cell * .25));
        for (var i = 0; i < _x.Length; i++)
        {
            var h = BarH + Grow * _tall[i];
            using (c.PushOpacity(i == _at || _tall[i] > .5 ? 1 : .8 + .2 * _tall[i]))
                c.DrawRectangle(Bar(i), null, new RoundedRect(new Rect(_x[i] - w / 2, Base - h, w, h), Math.Min(4, w / 2)));
        }
        // Lata zawsze, miesiące tam, gdzie się mieszczą.
        double free = -99;
        for (var i = 0; i < _x.Length; i++)
        {
            var p = First(i); var newYear = i == 0 || First(i - 1).Year != p.Year;
            if (!newYear && First(i - 1).Month == p.Month) continue;
            var x = _x[i] - w / 2; if (x < free) continue;
            var t = new FormattedText(newYear ? p.Year.ToString() : Polish.Months[p.Month - 1][..3], System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(Look.Print, weight: newYear ? FontWeight.SemiBold : FontWeight.Normal), 12.5, Look.Brush(newYear ? Look.Text : Look.Soft));
            if (!newYear) { var next = Enumerable.Range(i + 1, Math.Max(0, Math.Min(40, _x.Length - i - 1))).FirstOrDefault(k => First(k).Year != p.Year); if (next > 0 && x + t.Width + 8 > _x[next] - w / 2) continue; }
            c.DrawText(t, new Point(x, Base + 9)); free = x + t.Width + 10;
        }
        c.DrawRectangle(Look.Brush(Look.Text), null, new RoundedRect(new Rect(_mark - 9, Base + 3, 18, 3.5), 1.75));
        if (IsFocused && Classes.Contains(":focus-visible")) c.DrawRectangle(null, new Pen(Look.Brush(Look.Text), 2), new RoundedRect(new Rect(Bounds.Size).Deflate(1), 6));
    }
}
