using Album.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.Media.Imaging;

namespace Album.UI;

/// <summary>Zdjęcie na całym oknie: wyrasta z kartki, daje się powiększać kółkiem i przesuwać, a w pokazie powoli płynie.</summary>
public sealed class BigPhoto : Control
{
    sealed class Face { public Bitmap? Pic; public double Aspect = 1.5, Shift, Seen = 1, Drift; public int Seed; }

    public Thickness Pad { get; set; } = new(28, 58, 28, 66);
    readonly bool _show;
    Face _now = new(); Face? _was; Rect? _from; double _grown = 1;
    double _zoom = 1, _zoomTo = 1; Point _pan, _panTo; bool _gliding; Anim? _swap, _grow; int _seed;
    Point? _press; Point _panAt; double _pull; bool _pulled; long _clicked;
    public event Action<int>? Swiped;
    public event Action? Clicked;
    /// <summary>Zdjęcie wyszło poza swoje miejsce albo do niego wróciło.</summary>
    public event Action<bool>? Zoomed;
    public double Zoom => _zoomTo;

    public BigPhoto(bool show) { _show = show; Cursor = Cursor.Default; if (show) Pad = default; ClipToBounds = false; }

    // ---------- co widać ----------

    public void Change(Bitmap? pic, double aspect, int by)
    {
        var fresh = new Face { Pic = pic, Aspect = pic is null ? aspect : pic.Size.Width / pic.Size.Height, Seed = ++_seed };
        _swap?.Stop(); if (_zoomTo > 1.02) Zoomed?.Invoke(false); _zoom = _zoomTo = 1; _pan = _panTo = default;
        if (by == 0 || _now.Pic is null && _was is null && !_show) { _now = fresh; _was = null; InvalidateVisual(); return; }
        _was = _now; _now = fresh; double start = _pull, wide = Bounds.Width; _pull = 0; var was = _was;
        fresh.Seen = 0; was.Shift = start;
        _swap = Anim.Run(this, _show ? 1100 : 400, t =>
        {
            fresh.Seen = t; was.Seen = _show ? 1 - Math.Max(0, t * 2 - 1) : Math.Max(0, 1 - t * 1.5);
            if (!_show) { fresh.Shift = by * wide * .6 * (1 - t); was.Shift = start + (-by * wide * .6 - start) * t; }
            InvalidateVisual();
        }, () => { if (_was == was) _was = null; }, _show ? Anim.InOut : Anim.Out);
    }

    /// <summary>To samo zdjęcie w lepszej jakości albo kolejna klatka filmiku.</summary>
    public void Refine(Bitmap pic) { _now.Pic = pic; _now.Aspect = pic.Size.Width / pic.Size.Height; InvalidateVisual(); }

    public void Grow(Rect from) { _from = from; _grown = 0; _grow?.Stop(); _grow = Anim.Run(this, 460, t => { _grown = t; InvalidateVisual(); }, () => _from = null, Anim.InOut); }
    public void Shrink(Rect? to, Action done)
    {
        _grow?.Stop(); _swap?.Stop(); _was = null; _now.Seen = 1; _now.Shift = 0; var zoom = _zoom; var pan = _pan; _from = to;
        _grow = Anim.Run(this, 380, t => { _grown = 1 - t; _zoom = zoom + (1 - zoom) * t; _pan = pan * (1 - t); if (to is null) _now.Seen = 1 - t; InvalidateVisual(); }, done, Anim.InOut);
    }

    /// <summary>W pokazie kadr powoli się przybliża albo oddala.</summary>
    public void Drift(TimeSpan time) { if (!_show || !Motion.Allowed) return; var f = _now; Anim.Run(this, time.TotalMilliseconds + 1400, t => { f.Drift = t; if (f == _now || f == _was) InvalidateVisual(); }, null, x => x); }

    Rect Fit(double aspect)
    {
        var room = new Rect(Bounds.Size).Deflate(Pad); var w = Math.Min(room.Width, room.Height * aspect); var h = w / aspect;
        return new Rect(room.Center.X - w / 2, room.Center.Y - h / 2, w, h);
    }

    Rect Where(Face f)
    {
        var r = Fit(f.Aspect);
        if (_show)
        {
            var k = f.Seed % 2 == 0 ? 1 + .09 * f.Drift : 1.09 - .09 * f.Drift; var way = (f.Seed % 4 - 1.5) * .016 * (f.Drift - .5);
            r = new Rect(r.Center.X - r.Width * k / 2 + r.Width * way, r.Center.Y - r.Height * k / 2, r.Width * k, r.Height * k);
        }
        if (f == _now) r = new Rect(r.Center.X + _pan.X - r.Width * _zoom / 2 + (_was is null ? _pull : 0), r.Center.Y + _pan.Y - r.Height * _zoom / 2, r.Width * _zoom, r.Height * _zoom);
        if (_from is { } a) { var t = _grown; r = new Rect(a.X + (r.X - a.X) * t, a.Y + (r.Y - a.Y) * t, a.Width + (r.Width - a.Width) * t, a.Height + (r.Height - a.Height) * t); }
        return r.Translate(new Vector(f.Shift, 0));
    }

    public override void Render(DrawingContext c)
    {
        c.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_was is not null) Paint(_was); Paint(_now);
        void Paint(Face f)
        {
            if (f.Pic is null || f.Seen <= 0) return;
            var r = Where(f); var fast = _from is not null || _was is not null || _gliding || _show;
            using (c.PushOpacity(f.Seen))
            using (c.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = fast ? BitmapInterpolationMode.LowQuality : BitmapInterpolationMode.HighQuality }))
            using (c.PushClip(new RoundedRect(r, _show ? 0 : 8)))
            {
                // Kartka przycina kadr do swoich proporcji, więc w locie przycięcie płynnie znika.
                var s = f.Pic.Size; var k = Math.Max(r.Width / s.Width, r.Height / s.Height);
                c.DrawImage(f.Pic, new Rect((s.Width - r.Width / k) / 2, (s.Height - r.Height / k) / 2, r.Width / k, r.Height / k), r);
            }
        }
    }

    // ---------- powiększanie i przesuwanie ----------

    public void ZoomTo(double z, Point? about = null)
    {
        var was = _zoomTo > 1.02; Dispatcher.UIThread.Post(() => { var now = _zoomTo > 1.02; if (now != was) Zoomed?.Invoke(now); });
        z = Math.Clamp(z, 1, 8); var r = Fit(_now.Aspect); var at = about ?? r.Center;
        // Punkt pod kursorem zostaje pod kursorem.
        var k = z / _zoomTo; var c = r.Center + _panTo; _panTo = Hold(new Point(at.X - (at.X - c.X) * k - r.Center.X, at.Y - (at.Y - c.Y) * k - r.Center.Y), z); _zoomTo = z;
        Glide();
    }

    Point Hold(Point p, double z)
    {
        var r = Fit(_now.Aspect); double x = Math.Max(0, (r.Width * z - Bounds.Width) / 2 + (z > 1 ? 40 : 0)), y = Math.Max(0, (r.Height * z - Bounds.Height) / 2 + (z > 1 ? 60 : 0));
        return new Point(Math.Clamp(p.X, -x, x), Math.Clamp(p.Y, -y, y));
    }

    void Glide()
    {
        Cursor = new Cursor(_zoomTo > 1 ? StandardCursorType.SizeAll : StandardCursorType.Arrow);
        if (_gliding || TopLevel.GetTopLevel(this) is not { } top) return;
        _gliding = true;
        void Tick(TimeSpan _)
        {
            var step = Motion.Allowed ? .3 : 1; _zoom += (_zoomTo - _zoom) * step; _pan += (_panTo - _pan) * step;
            var rest = Math.Abs(_zoomTo - _zoom) < .002 && Math.Abs(_panTo.X - _pan.X) + Math.Abs(_panTo.Y - _pan.Y) < .3;
            if (rest) { _zoom = _zoomTo; _pan = _panTo; _gliding = false; } else top.RequestAnimationFrame(Tick);
            InvalidateVisual();
        }
        top.RequestAnimationFrame(Tick);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (_show || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.ClickCount == 2) { _clicked = 0; ZoomTo(_zoomTo > 1 ? 1 : 2.5, e.GetPosition(this)); return; }
        _press = e.GetPosition(this); _panAt = _panTo; _pulled = false; e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_press is not { } from) return;
        var d = e.GetPosition(this) - from; if (Math.Abs(d.X) + Math.Abs(d.Y) > 6) _pulled = true;
        if (_zoomTo > 1) { _panTo = Hold(_panAt + d, _zoomTo); Glide(); } else if (_was is null) { _pull = d.X; InvalidateVisual(); }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_press is null) return;
        _press = null; e.Pointer.Capture(null);
        if (!_pulled) { var now = _clicked = Environment.TickCount64; Avalonia.Threading.DispatcherTimer.RunOnce(() => { if (_clicked == now) Clicked?.Invoke(); }, TimeSpan.FromMilliseconds(260)); return; }
        if (_zoomTo > 1 || _pull == 0) return;
        var way = _pull < -Bounds.Width * .09 ? 1 : _pull > Bounds.Width * .09 ? -1 : 0; var was = _now;
        if (way != 0) Swiped?.Invoke(way);
        if (_now == was && _pull != 0) { var p = _pull; Anim.Run(this, 260, t => { if (_press is null && _now == was) { _pull = p * (1 - t); InvalidateVisual(); } }); }
    }
}

/// <summary>Pasek miniatur na dole: sąsiednie zdjęcia, bieżące większe i pośrodku.</summary>
public sealed class FilmStrip : Control
{
    const double Cell = 58; readonly IReadOnlyList<MediaItem> _items; readonly Media.Pictures _pictures; double _at; Anim? _a; readonly HashSet<string> _asked = [];
    public event Action<int>? Chosen;
    public FilmStrip(IReadOnlyList<MediaItem> items, int at, Media.Pictures pictures) { _items = items; _at = at; _pictures = pictures; Height = 66; Cursor = new Cursor(StandardCursorType.Hand); RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.MediumQuality); }
    public void Go(int to) { var from = _at; _a?.Stop(); _a = Anim.Run(this, 380, t => { _at = from + (to - from) * t; InvalidateVisual(); }); }
    double X(int i) { var d = i - _at; return Bounds.Width / 2 + d * Cell + Math.Clamp(d, -1, 1) * 10; }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        e.Handled = true; var x = e.GetPosition(this).X;
        var near = Enumerable.Range(Math.Max(0, (int)_at - 40), 82).Where(i => i < _items.Count).MinBy(i => Math.Abs(X(i) - x)); if (Math.Abs(X(near) - x) < Cell) Chosen?.Invoke(near);
    }
    public override void Render(DrawingContext c)
    {
        c.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); var many = (int)(Bounds.Width / Cell / 2) + 2;
        for (var i = Math.Max(0, (int)_at - many); i <= Math.Min(_items.Count - 1, (int)_at + many); i++)
        {
            var near = Math.Max(0, 1 - Math.Abs(i - _at)); double s = 48 + 16 * near; var r = new Rect(X(i) - s / 2, (Bounds.Height - s) / 2, s, s); var shape = new RoundedRect(r, 6);
            var pic = _pictures.Any(_items[i]);
            if (_pictures.Ready(_items[i]) is null && !_items[i].Broken && _asked.Add(_items[i].Key)) _pictures.Get(_items[i]).ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual));
            using (c.PushOpacity(.55 + .45 * near)) using (c.PushClip(shape))
                if (pic is null) c.FillRectangle(Look.Brush(Color.FromArgb(40, 255, 255, 255)), r);
                else { var m = Math.Min(pic.Size.Width, pic.Size.Height); c.DrawImage(pic, new Rect((pic.Size.Width - m) / 2, (pic.Size.Height - m) / 2, m, m), r); }
            if (near > .5) c.DrawRectangle(null, new Pen(Brushes.White, 2 * near), shape);
        }
    }
}

/// <summary>Postęp filmiku. Klik albo przeciągnięcie przewija.</summary>
public sealed class Scrub : Control
{
    double _v; bool _down; public event Action<double>? Moved; public bool Held => _down;
    public double Value { get => _v; set { if (_down) return; _v = value; InvalidateVisual(); } }
    public Scrub() { Height = 22; Width = 420; Cursor = new Cursor(StandardCursorType.Hand); }
    void To(PointerEventArgs e) { _v = Math.Clamp(e.GetPosition(this).X / Bounds.Width, 0, 1); Moved?.Invoke(_v); InvalidateVisual(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { _down = true; e.Pointer.Capture(this); To(e); e.Handled = true; }
    protected override void OnPointerMoved(PointerEventArgs e) { if (_down) To(e); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { _down = false; e.Pointer.Capture(null); }
    public override void Render(DrawingContext c)
    {
        c.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); double y = Bounds.Height / 2, w = Bounds.Width;
        c.DrawRectangle(Look.Brush(Color.FromArgb(80, 255, 255, 255)), null, new RoundedRect(new Rect(0, y - 2, w, 4), 2)); c.DrawRectangle(Brushes.White, null, new RoundedRect(new Rect(0, y - 2, w * _v, 4), 2)); c.DrawEllipse(Brushes.White, null, new Point(w * _v, y), 7, 7);
    }
}
