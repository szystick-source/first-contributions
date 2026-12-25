using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Album.UI;

/// <summary>Zdjęcie w narożnikach, pod nim odręczny podpis i serduszko.</summary>
public sealed class PhotoCard : Canvas
{
    public PhotoCard(Placed p, int month, UserData user, Pictures pictures, Action<MediaItem> open, Action favoriteChanged)
    {
        Width = p.W; Height = p.H + Paginator.CaptionH;
        SetLeft(this, p.X); SetTop(this, p.Y);
        RenderTransformOrigin = new RelativePoint(p.W / 2, p.H / 2, RelativeUnit.Absolute);
        RenderTransform = new RotateTransform(p.Tilt);
        Background = Brushes.Transparent;

        var photo = new PhotoFace(p.Item, month, pictures) { Width = p.W, Height = p.H };
        photo.Open += () => open(p.Item);
        Children.Add(photo);

        var ink = Look.Ink(month);
        var heart = new HeartButton(ink) { On = user.IsFavorite(p.Item), Width = 34, Height = 34 };
        SetLeft(heart, p.W - 32); SetTop(heart, p.H + 6);
        heart.Toggled += () => { heart.On = user.ToggleFavorite(p.Item); favoriteChanged(); };

        var caption = new CaptionBox(user.Caption(p.Item), ink, p.W - 36, 19) { Width = p.W - 36, Height = 40 };
        SetLeft(caption, 0); SetTop(caption, p.H + 4);
        caption.Commit += t => user.SetCaption(p.Item, t);
        Children.Add(caption); Children.Add(heart);

        void Show() { var over = IsPointerOver || caption.IsFocused || photo.IsFocused || heart.IsFocused; heart.Hint = over; caption.Hint = over; }
        PointerEntered += (_, _) => Show(); PointerExited += (_, _) => Show();
        GotFocus += (_, _) => Show(); LostFocus += (_, _) => Dispatcher.UIThread.Post(Show);
        Show();
    }
}

/// <summary>Sama odbitka. Klik albo Enter otwiera ją w dużym widoku.</summary>
public sealed class PhotoFace : Control
{
    readonly MediaItem _item; readonly int _month;
    Bitmap? _pic; bool _failed;
    public event Action? Open;

    public PhotoFace(MediaItem item, int month, Pictures pictures)
    {
        _item = item; _month = month;
        Focusable = true; Cursor = new Cursor(StandardCursorType.Hand);
        Quick = false;
        AutomationProperties.SetName(this, (item.Kind == MediaKind.Film ? "Filmik, " : "Zdjęcie, ") + Polish.Day(item.Taken));
        _pic = pictures.Ready(item);
        if (item.Broken) _failed = true;
        else if (_pic is null) _ = Load(pictures);
    }

    public bool Quick { set { RenderOptions.SetBitmapInterpolationMode(this, value ? BitmapInterpolationMode.LowQuality : BitmapInterpolationMode.HighQuality); InvalidateVisual(); } }

    async Task Load(Pictures pictures)
    {
        _pic = await pictures.Get(_item);
        _failed = _pic is null;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left && new Rect(Bounds.Size).Contains(e.GetPosition(this))) { e.Handled = true; Open?.Invoke(); }
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { Focus(); e.Handled = true; }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Open?.Invoke(); } }
    protected override void OnGotFocus(GotFocusEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
    protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }

    public override void Render(DrawingContext c)
    {
        double w = Bounds.Width, h = Bounds.Height;
        var all = new Rect(0, 0, w, h);
        c.FillRectangle(Look.Brush(Color.FromArgb(50, 0, 0, 0)), all.Translate(new Vector(1.5, 2.5)));
        c.FillRectangle(Look.Brush(Look.Mix(Look.Paper(_month), Colors.Black, 0.18)), all);
        if (_pic is not null)
        {
            // Kadr bez rozciągania, gdy proporcje klatki różnią się od zapisanych.
            var s = _pic.Size; var k = Math.Max(w / s.Width, h / s.Height);
            var src = new Rect((s.Width - w / k) / 2, (s.Height - h / k) / 2, w / k, h / k);
            c.DrawImage(_pic, src, all);
        }
        else if (_failed)
        {
            var t = new FormattedText("Nie da się otworzyć\n" + _item.Name, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Print), 14, Look.Brush(Look.Ink(_month)))
            { MaxTextWidth = Math.Max(20, w - 40), TextAlignment = TextAlignment.Center };
            c.DrawText(t, new Point(20, (h - t.Height) / 2));
        }
        if (_item.Kind == MediaKind.Film && !_failed) FilmMark(c, w, h);

        var corner = Look.Brush(Look.Corner(_month)); var edge = new Pen(Look.Brush(Look.Mix(Look.Corner(_month), Colors.White, 0.14)), 1);
        double L = Math.Min(23, Math.Min(w, h) * 0.2), o = 5;
        Corner(new(-o, -o), new(L, -o), new(-o, L)); Corner(new(w + o, -o), new(w - L, -o), new(w + o, L));
        Corner(new(-o, h + o), new(L, h + o), new(-o, h - L)); Corner(new(w + o, h + o), new(w - L, h + o), new(w + o, h - L));
        void Corner(Point a, Point b, Point d)
        {
            var g = new StreamGeometry();
            using (var s = g.Open()) { s.BeginFigure(a, true); s.LineTo(b); s.LineTo(d); s.EndFigure(true); }
            c.DrawGeometry(corner, null, g); c.DrawLine(edge, b, d);
        }
        if (IsFocused && IsKeyboardFocusWithin && FocusByKeyboard) c.DrawRectangle(new Pen(Look.Brush(Look.Ink(_month)), 3), all.Inflate(9));
    }

    bool FocusByKeyboard => Classes.Contains(":focus-visible");

    void FilmMark(DrawingContext c, double w, double h)
    {
        var r = Math.Min(30, Math.Min(w, h) * 0.18); var m = new Point(w / 2, h / 2);
        c.DrawEllipse(Look.Brush(Look.Paper(_month)), null, m, r, r);
        var g = new StreamGeometry();
        using (var s = g.Open()) { s.BeginFigure(m + new Vector(-r * .3, -r * .45), true); s.LineTo(m + new Vector(r * .5, 0)); s.LineTo(m + new Vector(-r * .3, r * .45)); s.EndFigure(true); }
        c.DrawGeometry(Look.Brush(Look.Ink(_month)), null, g);
    }
}

public sealed class HeartButton : Control
{
    readonly Color _ink; bool _on, _hint;
    public event Action? Toggled;
    public bool On { get => _on; set { _on = value; AutomationProperties.SetName(this, value ? "Usuń z ulubionych" : "Dodaj do ulubionych"); ToolTip.SetTip(this, value ? "Usuń z ulubionych" : "Dodaj do ulubionych"); InvalidateVisual(); } }
    public bool Hint { set { _hint = value; InvalidateVisual(); } }
    public HeartButton(Color ink) { _ink = ink; Focusable = true; Cursor = new Cursor(StandardCursorType.Hand); On = false; }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { Focus(); e.Handled = true; Toggled?.Invoke(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Toggled?.Invoke(); } }

    public override void Render(DrawingContext c)
    {
        c.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        using (c.PushTransform(Matrix.CreateTranslation((Bounds.Width - 24) / 2, (Bounds.Height - 24) / 2)))
        {
            if (_on) c.DrawGeometry(Look.Brush(Color.Parse("#E5354B")), new Pen(Look.Brush(Colors.White), 1.6), Look.Heart);
            else c.DrawGeometry(null, new Pen(Look.Brush(Color.FromArgb(_hint ? (byte)255 : (byte)105, _ink.R, _ink.G, _ink.B)), 1.8), Look.Heart);
        }
    }
}

/// <summary>Podpis pisany wprost na papierze. Długi tekst maleje, żeby zmieścił się pod zdjęciem.</summary>
public sealed class CaptionBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(CaptionBox);
    readonly double _room, _size; string _saved;
    public event Action<string>? Commit;
    public bool Hint { set => Watermark = value ? "Dodaj podpis" : ""; }

    public CaptionBox(string text, Color ink, double room, double size)
    {
        _room = room; _size = size; _saved = text;
        FontFamily = Look.Hand; Foreground = Look.Brush(ink); CaretBrush = Look.Brush(ink);
        SelectionBrush = Look.Brush(Color.FromArgb(110, 90, 150, 220)); SelectionForegroundBrush = Look.Brush(ink);
        MaxLength = 140; Text = text; VerticalContentAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(this, "Podpis pod zdjęciem");
        FitText();
    }

    void FitText()
    {
        var t = new FormattedText(Text ?? "", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Hand), _size, null);
        var fits = _size * (_room - 6) / Math.Max(1, t.WidthIncludingTrailingWhitespace);
        FontSize = Math.Clamp(fits, 12, _size);
        ToolTip.SetTip(this, fits < 12 ? Text : null); // dymek tylko, gdy podpis się nie mieści
    }

    public void Save() { if ((Text ?? "") == _saved) return; _saved = Text ?? ""; Commit?.Invoke(_saved); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        // Zapis po każdej literze: podpis nie zginie nawet przy nagłym zamknięciu.
        if (e.Property == TextProperty && Commit is not null) { FitText(); Save(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape) { e.Handled = true; Save(); TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus(); return; }
        base.OnKeyDown(e);
    }
}
