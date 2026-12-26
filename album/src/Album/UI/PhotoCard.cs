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
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Album.UI;

/// <summary>Zdjęcie z podpisem i serduszkiem.</summary>
public sealed class PhotoCard : Canvas
{
    public PhotoFace Face { get; }
    public MediaItem Item { get; }

    public PhotoCard(Placed p, UserData user, Pictures pictures, Action<MediaItem> open, Action favoriteChanged)
    {
        Item = p.Item;
        Width = p.W; Height = p.H; SetLeft(this, p.X); SetTop(this, p.Y); Background = Brushes.Transparent; ClipToBounds = false;

        Face = new PhotoFace(p.Item, pictures) { Width = p.W, Height = p.H };
        Face.Open += () => open(p.Item);

        var heart = new HeartButton { On = user.IsFavorite(p.Item), Width = 40, Height = 40 };
        SetLeft(heart, p.W - 42); SetTop(heart, 2);
        heart.Toggled += () => { heart.On = user.ToggleFavorite(p.Item); heart.Beat(); favoriteChanged(); };

        // Podpis leży na dole zdjęcia, na cieniu, który pojawia się tylko wtedy, gdy jest co czytać.
        var shade = new Border { Width = p.W, Height = Math.Min(p.H, 84), CornerRadius = new CornerRadius(0, 0, 8, 8), IsHitTestVisible = false, Opacity = 0, Background = Shade };
        SetTop(shade, p.H - shade.Height);
        var caption = new CaptionBox(user.Caption(p.Item), Colors.White, p.W - 24, 14) { Width = p.W - 24, Height = 30 };
        SetLeft(caption, 12); SetTop(caption, p.H - 37);
        // Pole ma szerokość napisu, żeby klik w dół zdjęcia je otwierał. Rozszerza się dopiero przy pisaniu.
        void Snug() => caption.Width = caption.IsFocused ? p.W - 24 : Math.Min(p.W - 24, caption.Taken);
        Snug(); caption.GotFocus += (_, _) => Snug(); caption.LostFocus += (_, _) => Snug();
        caption.Commit += t => user.SetCaption(p.Item, t);
        Children.Add(Face); Children.Add(shade); Children.Add(caption); Children.Add(heart);
        Anim? shading = null; double shown = 0;

        void Show()
        {
            var over = IsPointerOver || caption.IsFocused || Face.IsFocused || heart.IsFocused;
            heart.Hint = over; caption.Hint = over; Face.Lift(IsPointerOver || Face.IsFocused);
            double from = shade.Opacity, to = over || caption.Text?.Length > 0 ? 1 : 0; if (to == shown) return;
            shown = to; shading?.Stop(); shading = Anim.Run(shade, 180, t => shade.Opacity = from + (to - from) * t);
        }
        PointerEntered += (_, _) => Show(); PointerExited += (_, _) => Show();
        GotFocus += (_, _) => Show(); LostFocus += (_, _) => Dispatcher.UIThread.Post(Show);
        Show();
    }

    static readonly IBrush Shade = new Avalonia.Media.Immutable.ImmutableLinearGradientBrush([new(0, Color.FromArgb(0, 0, 0, 0)), new(1, Color.FromArgb(165, 0, 0, 0))], 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative));

    /// <summary>Zdjęcie wsuwa się na swoje miejsce.</summary>
    public void Arrive(double delay)
    {
        var move = new TranslateTransform { Y = 26 }; var size = new ScaleTransform(.94, .94); RenderTransform = new TransformGroup { Children = { size, move } }; Opacity = 0;
        Dispatcher.UIThread.Post(() => Anim.Run(this, 480, t => { move.Y = 26 * (1 - t); size.ScaleX = size.ScaleY = .94 + .06 * t; Opacity = Math.Clamp(t * 1.4, 0, 1); }, () => RenderTransform = null, Anim.Slow, delay), DispatcherPriority.Loaded);
    }
}

/// <summary>Sama odbitka. Klik albo Enter otwiera ją w dużym widoku.</summary>
public sealed class PhotoFace : Control
{
    const double Round = 8; static readonly ImmutablePen Edge = new(new ImmutableSolidColorBrush(Color.FromArgb(28, 0, 0, 0)));
    readonly MediaItem _item;
    Bitmap? _pic, _blur; bool _failed; double _seen = 1, _lift; Anim? _lifting;
    public event Action? Open;

    public PhotoFace(MediaItem item, Pictures pictures)
    {
        _item = item;
        Focusable = true; Quick = false;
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
        AttachedToVisualTree += (_, _) => Shine();
        _ = Sketch(pictures);
        _pic = await pictures.Get(_item);
        _failed = _pic is null;
        Anim.Run(this, 320, t => { _seen = t; InvalidateVisual(); });
    }

    async Task Sketch(Pictures pictures) { if (await pictures.Rough(_item) is { } b && _pic is null) { _blur = b; _sharpish = true; InvalidateVisual(); } }
    bool _sharpish;
    double _shine = -1; bool _shining;
    /// <summary>Zanim zdjęcie się wczyta, po płytce przechodzi światło, więc widać, że coś się dzieje.</summary>
    void Shine()
    {
        if (_shining || !Motion.Allowed || TopLevel.GetTopLevel(this) is not { } top) return; _shining = true; TimeSpan? start = null;
        void Tick(TimeSpan now)
        {
            if (_pic is not null || _failed || TopLevel.GetTopLevel(this) is null) { _shining = false; _shine = -1; return; }
            start ??= now; var t = (now - start.Value).TotalSeconds; if (t > .15) { _shine = (t - .15) % 1.5 / 1.5; InvalidateVisual(); }
            top.RequestAnimationFrame(Tick);
        }
        top.RequestAnimationFrame(Tick);
    }

    /// <summary>Pod kursorem kadr się przybliża, a pod zdjęciem rośnie cień.</summary>
    public void Lift(bool up)
    {
        double from = _lift, to = up ? 1 : 0;
        if (from == to && _lifting is null) return;
        _lifting?.Stop();
        _lifting = Anim.Run(this, up ? 260 : 380, t =>
        {
            _lift = from + (to - from) * t;
            InvalidateVisual();
        }, () => _lifting = null, Anim.Out);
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
        // Kadr bez rozciągania, gdy proporcje klatki różnią się od zapisanych.
        void Whole(Bitmap b) { var s = b.Size; var k = Math.Max(w / s.Width, h / s.Height) * (1 + .045 * _lift); c.DrawImage(b, new Rect((s.Width - w / k) / 2, (s.Height - h / k) / 2, w / k, h / k), all); }
        c.DrawRectangle(Look.Brush(Look.Line), null, shape, _lift < .01 ? default : new BoxShadows(new BoxShadow { OffsetY = 6 * _lift, Blur = 20 * _lift, Color = Color.FromArgb((byte)((Look.Dark ? 120 : 56) * _lift), 0, 0, 0) }));
        // Zanim zdjęcie się wczyta, widać jego rozmyte kolory zamiast szarej płytki.
        if (_blur is not null && (_pic is null || _seen < 1)) using (c.PushClip(shape)) if (_sharpish) Whole(_blur); else c.DrawImage(_blur, new Rect(.5, .5, Tones.N - 1, Tones.N - 1), all);
        if (_pic is null && !_sharpish && _shine >= 0)
            using (c.PushClip(shape))
            {
                // Pas liczony od brzegu okna, więc światło przechodzi przez wszystkie płytki naraz.
                var wide = 420.0; var left = Parent is Control p ? p.Bounds.X : 0; var x = -wide + (1500 + wide) * _shine - left; byte a = (byte)(Look.Dark ? 20 : 90);
                c.FillRectangle(new Avalonia.Media.Immutable.ImmutableLinearGradientBrush([new(0, Color.FromArgb(0, 255, 255, 255)), new(.5, Color.FromArgb(a, 255, 255, 255)), new(1, Color.FromArgb(0, 255, 255, 255))], 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(1, 0, RelativeUnit.Relative)), new Rect(x, 0, wide, h));
            }
        if (_pic is not null)
            using (c.PushClip(shape)) using (c.PushOpacity(_seen))
                Whole(_pic);
        else if (_failed)
        {
            var t = new FormattedText("Nie da się otworzyć\n" + _item.Name, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Print), 14, Look.Brush(Look.Soft))
            { MaxTextWidth = Math.Max(20, w - 40), TextAlignment = TextAlignment.Center };
            c.DrawText(t, new Point(20, (h - t.Height) / 2));
        }
        c.DrawRectangle(null, Edge, new RoundedRect(all.Deflate(.5), Round)); // cienka krawędź, jak przy miniaturach w Windows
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
    public HeartButton() { Focusable = true; On = false; ClipToBounds = false; }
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

/// <summary>Podpis wpisywany wprost na zdjęciu. Długi tekst maleje, żeby się zmieścił.</summary>
public sealed class CaptionBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(CaptionBox);
    readonly double _room, _size; string _saved;
    public event Action<string>? Commit;
    /// <summary>Koniec pisania klawiszem: ktoś musi przejąć klawiaturę.</summary>
    public event Action? Ended;
    public bool Hint { set => Watermark = value ? "Dodaj podpis" : ""; }

    public CaptionBox(string text, Color ink, double room, double size)
    {
        _room = room; _size = size; _saved = text;
        Foreground = Look.Brush(ink); CaretBrush = Look.Brush(ink);
        SelectionBrush = Look.Brush(Color.FromArgb(110, 90, 150, 220)); SelectionForegroundBrush = Look.Brush(ink);
        MaxLength = 140; Text = text; VerticalContentAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(this, "Podpis zdjęcia");
        FitText();
    }

    /// <summary>Ile miejsca zajmuje sam napis.</summary>
    public double Taken => new FormattedText(string.IsNullOrEmpty(Text) ? "Dodaj podpis" : Text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Print), FontSize, null).WidthIncludingTrailingWhitespace + 24;

    void FitText()
    {
        var t = new FormattedText(Text ?? "", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Print), _size, null);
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
        if (e.Key is Key.Enter or Key.Escape) { e.Handled = true; Save(); TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus(); Ended?.Invoke(); return; }
        base.OnKeyDown(e);
    }
}
