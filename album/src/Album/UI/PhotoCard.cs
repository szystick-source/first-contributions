using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Album.UI;

/// <summary>Zdjęcie, pod nim odręczny podpis, a na nim serduszko.</summary>
public sealed class PhotoCard : Canvas
{
    public PhotoFace Face { get; }
    public MediaItem Item { get; }

    public PhotoCard(Placed p, UserData user, Pictures pictures, Action<MediaItem> open, Action favoriteChanged)
    {
        Item = p.Item;
        Width = p.W; Height = p.H + Paginator.CaptionH;
        SetLeft(this, p.X); SetTop(this, p.Y);
        Background = Brushes.Transparent;

        Face = new PhotoFace(p.Item, pictures) { Width = p.W, Height = p.H };
        Face.Open += () => open(p.Item);
        Children.Add(Face);

        var heart = new HeartButton { On = user.IsFavorite(p.Item), Width = 36, Height = 36 };
        SetLeft(heart, p.W - 42); SetTop(heart, p.H - 42);
        heart.Toggled += () => { heart.On = user.ToggleFavorite(p.Item); heart.Beat(); favoriteChanged(); };

        var caption = new CaptionBox(user.Caption(p.Item), Look.Text, p.W - 8, 19) { Width = p.W - 8, Height = 34, TextAlignment = TextAlignment.Center };
        SetLeft(caption, 4); SetTop(caption, p.H + 3);
        caption.Commit += t => user.SetCaption(p.Item, t);
        Children.Add(caption); Children.Add(heart);

        void Show()
        {
            var over = IsPointerOver || caption.IsFocused || Face.IsFocused || heart.IsFocused;
            heart.Hint = over; caption.Hint = over; ZIndex = over ? 5 : 0; Face.Lift(IsPointerOver || Face.IsFocused);
        }
        PointerEntered += (_, _) => Show(); PointerExited += (_, _) => Show();
        GotFocus += (_, _) => Show(); LostFocus += (_, _) => Dispatcher.UIThread.Post(Show);
        PointerMoved += (_, e) => Face.Lean(e.GetPosition(Face));
        Show();
    }

    /// <summary>Zdjęcie spada na kartkę.</summary>
    public void Arrive(double delay)
    {
        var move = new TranslateTransform { Y = 26 }; var size = new ScaleTransform(.94, .94); RenderTransform = new TransformGroup { Children = { size, move } }; Opacity = 0;
        Dispatcher.UIThread.Post(() => Anim.Run(this, 520, t => { move.Y = 26 * (1 - t); size.ScaleX = size.ScaleY = .94 + .06 * t; Opacity = Math.Clamp(t * 1.4, 0, 1); }, () => RenderTransform = null, Anim.Spring, delay), DispatcherPriority.Loaded);
    }
}

/// <summary>Sama odbitka. Klik albo Enter otwiera ją w dużym widoku.</summary>
public sealed class PhotoFace : Control
{
    const double Round = 8;
    readonly MediaItem _item;
    Bitmap? _pic, _blur; bool _failed; double _seen = 1, _lift; Anim? _lifting;
    readonly ScaleTransform _scale = new(); readonly Rotate3DTransform _lean = new() { Depth = 900 };
    public event Action? Open;

    public PhotoFace(MediaItem item, Pictures pictures)
    {
        _item = item;
        Focusable = true; Cursor = new Cursor(StandardCursorType.Hand);
        RenderTransform = new TransformGroup { Children = { _lean, _scale } };
        Quick = false;
        AutomationProperties.SetName(this, (item.Kind == MediaKind.Film ? "Filmik, " : "Zdjęcie, ") + Polish.Day(item.Taken));
        _pic = pictures.Ready(item);
        if (_pic is null) _blur = pictures.Tones.Blur(item);
        if (item.Broken) _failed = true;
        else if (_pic is null) _ = Load(pictures);
    }

    public Bitmap? Picture => _pic;
    public bool Quick { set { RenderOptions.SetBitmapInterpolationMode(this, value ? BitmapInterpolationMode.LowQuality : BitmapInterpolationMode.HighQuality); InvalidateVisual(); } }

    async Task Load(Pictures pictures)
    {
        _pic = await pictures.Get(_item);
        _failed = _pic is null;
        Anim.Run(this, 320, t => { _seen = t; InvalidateVisual(); });
    }

    /// <summary>Pod kursorem zdjęcie unosi się z kartki.</summary>
    public void Lift(bool up)
    {
        double from = _lift, to = up ? 1 : 0;
        if (from == to && _lifting is null) return;
        _lifting?.Stop();
        double ax = _lean.AngleX, ay = _lean.AngleY;
        _lifting = Anim.Run(this, up ? 260 : 380, t =>
        {
            _lift = from + (to - from) * t; _scale.ScaleX = _scale.ScaleY = 1 + .035 * _lift;
            if (!up) { _lean.AngleX = ax * (1 - t); _lean.AngleY = ay * (1 - t); }
            InvalidateVisual();
        }, () => _lifting = null, up ? Anim.Spring : Anim.Out);
    }

    /// <summary>I lekko pochyla się w stronę kursora.</summary>
    public void Lean(Point at)
    {
        if (!Motion.Allowed || _lift < .05) return;
        double x = Math.Clamp(at.X / Bounds.Width * 2 - 1, -1, 1), y = Math.Clamp(at.Y / Bounds.Height * 2 - 1, -1, 1);
        _lean.AngleY += (x * 5 - _lean.AngleY) * .35; _lean.AngleX += (-y * 5 - _lean.AngleX) * .35;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left && new Rect(Bounds.Size).Contains(e.GetPosition(this))) { e.Handled = true; Open?.Invoke(); }
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { Focus(); e.Handled = true; }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Open?.Invoke(); } }
    protected override void OnGotFocus(GotFocusEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
    protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }
    protected override AutomationPeer OnCreateAutomationPeer() => new PressPeer(this, () => Open?.Invoke());

    public override void Render(DrawingContext c)
    {
        double w = Bounds.Width, h = Bounds.Height;
        var all = new Rect(0, 0, w, h); var shape = new RoundedRect(all, Round);
        var dark = Look.Dark ? 1.7 : 1;
        c.DrawRectangle(Look.Brush(Look.Line), null, shape, new BoxShadows(
            new BoxShadow { OffsetY = 1 + 1 * _lift, Blur = 3, Color = Color.FromArgb((byte)(38 * dark), 10, 20, 35) },
            [new BoxShadow { OffsetY = 5 + 13 * _lift, Blur = 14 + 22 * _lift, Color = Color.FromArgb((byte)((30 + 26 * _lift) * dark), 10, 20, 35) }]));
        // Zanim zdjęcie się wczyta, widać jego rozmyte kolory zamiast szarej płytki.
        if (_blur is not null && (_pic is null || _seen < 1)) using (c.PushClip(shape)) c.DrawImage(_blur, new Rect(.5, .5, Tones.N - 1, Tones.N - 1), all);
        if (_pic is not null)
            using (c.PushClip(shape)) using (c.PushOpacity(_seen))
            {
                // Kadr bez rozciągania, gdy proporcje klatki różnią się od zapisanych.
                var s = _pic.Size; var k = Math.Max(w / s.Width, h / s.Height);
                c.DrawImage(_pic, new Rect((s.Width - w / k) / 2, (s.Height - h / k) / 2, w / k, h / k), all);
            }
        else if (_failed)
        {
            var t = new FormattedText("Nie da się otworzyć\n" + _item.Name, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Print), 14, Look.Brush(Look.Soft))
            { MaxTextWidth = Math.Max(20, w - 40), TextAlignment = TextAlignment.Center };
            c.DrawText(t, new Point(20, (h - t.Height) / 2));
        }
        if (_item.Kind == MediaKind.Film && !_failed) FilmMark(c, w, h);
        if (IsFocused && Classes.Contains(":focus-visible")) c.DrawRectangle(null, new Pen(Look.Brush(Look.Text), 2.5), new RoundedRect(all.Inflate(5), Round + 4));
    }

    void FilmMark(DrawingContext c, double w, double h)
    {
        var r = 24.0; var m = new Point(w / 2, h / 2);
        c.DrawEllipse(Look.Brush(Color.FromArgb(150, 15, 18, 24)), null, m, r, r);
        using (c.PushTransform(Matrix.CreateTranslation(m.X - 12, m.Y - 12))) c.DrawGeometry(Brushes.White, null, Icons.Movie);
    }
}

public sealed class HeartButton : Control
{
    static readonly Color Red = Color.Parse("#FF3B57");
    bool _on; double _see, _beat = 1, _burst = 1; Anim? _a, _b;
    public event Action? Toggled;
    public bool On { get => _on; set { _on = value; AutomationProperties.SetName(this, value ? "Usuń z ulubionych" : "Dodaj do ulubionych"); ToolTip.SetTip(this, value ? "Usuń z ulubionych" : "Dodaj do ulubionych"); InvalidateVisual(); } }
    /// <summary>Puste serduszko widać dopiero, gdy kursor jest nad zdjęciem.</summary>
    public bool Hint { set { double from = _see, to = value ? 1 : 0; if (from == to) return; _a?.Stop(); _a = Anim.Run(this, 180, t => { _see = from + (to - from) * t; InvalidateVisual(); }); } }
    public HeartButton() { Focusable = true; Cursor = new Cursor(StandardCursorType.Hand); On = false; ClipToBounds = false; }
    public void Beat()
    {
        _b?.Stop();
        _b = Anim.Run(this, _on ? 620 : 260, t => { _beat = _on ? 1 + .55 * Math.Sin(Math.PI * Math.Min(1, t * 1.5)) * (1 - t * .4) : 1 - .25 * Math.Sin(Math.PI * t); _burst = _on ? t : 1; InvalidateVisual(); });
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { Focus(); e.Handled = true; Toggled?.Invoke(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Toggled?.Invoke(); } }
    protected override AutomationPeer OnCreateAutomationPeer() => new PressPeer(this, () => Toggled?.Invoke());

    public override void Render(DrawingContext c)
    {
        var m = new Point(Bounds.Width / 2, Bounds.Height / 2);
        c.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        using (c.PushOpacity(_on ? 1 : _see))
        {
            c.DrawEllipse(Look.Brush(Color.FromArgb(130, 15, 18, 24)), null, m, 17, 17);
            if (_burst < 1)
                for (var i = 0; i < 9; i++)
                {
                    double a = i * Math.Tau / 9 - .3, d = 13 + 20 * _burst;
                    c.DrawEllipse(Look.Brush(Color.FromArgb((byte)(255 * (1 - _burst)), Red.R, Red.G, Red.B)), null, m + new Vector(Math.Cos(a) * d, Math.Sin(a) * d), 2.6 * (1 - _burst * .5), 2.6 * (1 - _burst * .5));
                }
            using (c.PushTransform(Matrix.CreateTranslation(-10, -10.4) * Matrix.CreateScale(_beat, _beat) * Matrix.CreateTranslation(m.X, m.Y)))
                c.DrawGeometry(_on ? Look.Brush(Red) : Brushes.White, null, _on ? Icons.HeartFull : Icons.Heart);
        }
    }
}

/// <summary>Dla czytników ekranu: własny element zachowuje się jak zwykły przycisk.</summary>
public sealed class PressPeer(Control owner, Action press) : ControlAutomationPeer(owner), IInvokeProvider
{
    public void Invoke() => press();
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
    protected override bool IsContentElementCore() => true;
    protected override bool IsControlElementCore() => true;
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
