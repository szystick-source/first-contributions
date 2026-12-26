using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Album.UI;

/// <summary>Jedno zdjęcie na całym oknie. Ten sam widok prowadzi pokaz na całym ekranie.</summary>
public sealed class Viewer : ThemeVariantScope
{
    readonly UserData _user; readonly Pictures _pictures; readonly IReadOnlyList<MediaItem> _items; readonly bool _show;
    readonly Panel _all = new();
    readonly Glow _glow = new() { Base = Color.Parse("#161616"), Strength = .32 };
    readonly BigPhoto _photo;
    readonly Panel _chrome = new();
    readonly TextBlock _day = new() { FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }, _count = new() { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Foreground = Soft };
    readonly TextBlock _trouble = new() { FontSize = 18, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
    readonly Panel _under = new() { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
    readonly Border _tape; readonly FilmStrip _strip; readonly Scrub _scrub = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _player; readonly Border _playerBox; readonly Button _heart, _live, _play, _prev, _nxt, _like, _minis; readonly SimilarPane _similar; bool _likeUp; double _room;
    readonly Border _hint; readonly TextBlock _slideWords = new() { FontSize = 26, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    readonly DispatcherTimer _next = new() { Interval = SlideTime }, _idle = new() { Interval = TimeSpan.FromSeconds(2.6) }, _clock = new() { Interval = TimeSpan.FromMilliseconds(100) };
    static readonly IBrush Soft = Look.Brush(Color.Parse("#B4BAC4"));
    Film? _film; WriteableBitmap? _frame; bool _paused, _ended, _awake = true, _gone; int _pending, _at, _turn; Rect? _from;

    public static TimeSpan SlideTime { get; set; } = TimeSpan.FromSeconds(5);
    public event Action? Closed;
    /// <summary>Pokaz od tego zdjęcia.</summary>
    public event Action? ShowWanted;
    public MediaItem Current => _items[_at];
    public bool IsShow => _show;
    public Film? Playing => _film;
    public StackPanel Tools { get; } = new() { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };

    public Viewer(IReadOnlyList<MediaItem> items, int at, bool show, UserData user, Pictures pictures, Rect? from = null, double frameWidth = 0)
    {
        _items = items; _at = at; _show = show; _user = user; _pictures = pictures; _from = from;
        RequestedThemeVariant = ThemeVariant.Dark; Focusable = true; TextElementForeground();
        _photo = new BigPhoto(show); _photo.Swiped += Step; _photo.Clicked += () => { if (Current.Kind == MediaKind.Film) TogglePause(); };

        // U góry: powrót i data po lewej, czynności po prawej, tuż przy przyciskach okna.
        var back = Tool(Icons.Back, "Wróć do albumu", Close);
        _heart = Tool(Icons.Heart, "Dodaj do ulubionych", ToggleHeart);
        _live = Tool(Icons.Live, "Pokaż ruch", () => { if (Current.MotionPath is { } m) Play(m, _turn); }, "Pokaż ruch");
        var run = Tool(Icons.Play, "Pokaz od tego zdjęcia", () => ShowWanted?.Invoke());
        _like = Tool(Icons.Similar, "Podobne chwile", () => Similar(!_likeUp), "Podobne"); ToolTip.SetTip(_like, "Pokaż podobne zdjęcia z innych dni (P)"); _similar = new SimilarPane(items, pictures); _similar.Chosen += i => { Focus(); Jump(i); };
        _minis = Tool(Icons.Pictures, "Miniatury", () => Pin(!_pinned), "Miniatury"); ToolTip.SetTip(_minis, "Pokaż miniatury na dole (M)");
        Tools.Children.Add(_live); Tools.Children.Add(_minis); Tools.Children.Add(_like); Tools.Children.Add(run); Tools.Children.Add(_heart);
        var top = new DockPanel { Height = 44, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, Margin = new Thickness(12, 0, frameWidth + 14, 0) };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { back, _day, _count } }; DockPanel.SetDock(left, Dock.Left); DockPanel.SetDock(Tools, Dock.Right);
        top.Children.Add(left); top.Children.Add(Tools); top.Children.Add(new Panel()); Bar = top;

        _prev = Side(Icons.Left, "Poprzednie zdjęcie", -1); _nxt = Side(Icons.Right, "Następne zdjęcie", 1);
        _play = Tool(Icons.Pause, "Zatrzymaj", TogglePause);
        _player = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Children = { _play, _scrub } };
        _playerBox = new Border { Child = _player, Background = Look.Brush(Color.FromArgb(215, 32, 32, 32)), CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 4, 18, 4), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 84), IsVisible = false };
        _scrub.Moved += v => { if (_film is not null) _film.Position = v; };
        _clock.Tick += (_, _) => { if (_film is { } f && !_scrub.Held) _scrub.Value = Math.Clamp(f.Position, 0, 1); };

        // Miniatury wysuwają się, gdy kursor zjeżdża na dół.
        _strip = new FilmStrip(items, at, pictures); _strip.Chosen += Jump;
        _tape = new Border { Child = _strip, Height = 82, Padding = new Thickness(0, 8), VerticalAlignment = VerticalAlignment.Bottom, Background = Look.Brush(Color.FromArgb(235, 32, 32, 32)), RenderTransform = new TranslateTransform { Y = 90 }, IsVisible = false };

        _hint = new Border { Background = Look.Brush(Color.FromArgb(200, 32, 32, 32)), CornerRadius = new CornerRadius(8), Padding = new Thickness(18, 10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 26, 0, 0), Opacity = 0, IsHitTestVisible = false,
            Child = new TextBlock { Text = "Esc kończy pokaz, spacja go zatrzymuje", Foreground = Brushes.White, FontSize = 15 } };

        _all.Children.Add(_glow); _all.Children.Add(_photo); _all.Children.Add(_trouble);
        if (show) { _under.Margin = new Thickness(60, 0, 60, 36); _all.Children.Add(_under); }
        else { _photo.Zoomed += Over; foreach (var c in new Control[] { _dim, _prev, _nxt, top, _under, _playerBox, _tape, _similar }) _chrome.Children.Add(c); _all.Children.Add(_chrome); }
        _all.Children.Add(_hint); Child = _all;

        _next.Tick += (_, _) => Step(1); _idle.Tick += (_, _) => Rest();
        Point? last = null;
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            var p = e.GetPosition(this); var moved = last is { } l && Math.Abs(p.X - l.X) + Math.Abs(p.Y - l.Y) > 3; if (last is null || moved) last = p; if (!moved) return;
            Wake(); if (!_show && !_pinned) Tape(!_likeUp && p.Y > Bounds.Height - (_tape.IsVisible ? 92 : 26));
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        PointerPressed += (_, e) => { if (_show) Step(1); };
        PointerWheelChanged += (_, e) => { if (!_show) { Wake(); _photo.ZoomTo(_photo.Zoom * Math.Pow(1.28, e.Delta.Y), e.GetPosition(_photo)); } };
        AttachedToVisualTree += (_, _) => { _glow.Opacity = _chrome.Opacity = 0; if (_from is not null) _photo.Opacity = 0; Load(0); Focus(); Wake(); Dispatcher.UIThread.Post(Enter, DispatcherPriority.Loaded); };
        DetachedFromVisualTree += (_, _) => { _next.Stop(); _idle.Stop(); _clock.Stop(); _turn++; StopFilm(); };
    }

    public Control Bar { get; }
    public double CaptionShown => _under.Opacity;
    void TextElementForeground() => Avalonia.Controls.Documents.TextElement.SetForeground(this, Brushes.White);

    static Button Tool(Geometry icon, string name, Action act, string? text = null)
    {
        object content = new Glyph(icon, 20);
        if (text is not null) content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Glyph(icon, 18), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } } };
        var b = new Button { Content = content, MinWidth = 40 }; b.Click += (_, _) => act(); AutomationProperties.SetName(b, name); ToolTip.SetTip(b, name); return b;
    }

    Button Side(Geometry icon, string name, int by)
    {
        var b = new Button { Content = new Glyph(icon, 24, 24), Width = 76, HorizontalAlignment = by < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, Margin = new Thickness(0, 60, 0, 120) };
        b.Classes.Add("strzalka"); if (by < 0) b.Classes.Add("wstecz"); b.HorizontalAlignment = by < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right; b.Click += (_, _) => Step(by); AutomationProperties.SetName(b, name); return b;
    }

    // ---------- wejście, wyjście, spokój ----------

    void Enter()
    {
        if (_gone) return;
        _photo.Opacity = 1; Anim.Run(_glow, 380, t => _glow.Opacity = t);
        if (!_show) { _fade = Anim.Run(_chrome, 300, t => _chrome.Opacity = t, null, Anim.Out, 220); if (_from is { } f) _photo.Grow(f); }
        else Hint();
    }

    /// <summary>Zdjęcie wraca na kartkę, reszta gaśnie.</summary>
    public void Leave(Rect? to, Action done)
    {
        if (_gone) return;
        _gone = true; _next.Stop(); _idle.Stop(); _turn++; StopFilm(true); IsHitTestVisible = false; Cursor = Cursor.Default;
        Anim.Run(_glow, 340, t => { _glow.Opacity = 1 - t; _chrome.Opacity = Math.Min(_chrome.Opacity, 1 - Math.Min(1, t * 2)); _under.Opacity = Math.Min(_under.Opacity, 1 - t); _hint.Opacity = Math.Min(_hint.Opacity, 1 - t); });
        _photo.Shrink(to, done);
    }

    void Wake()
    {
        if (_gone) return;
        _idle.Stop(); _idle.Start(); if (_show) { Cursor = Cursor.Default; if (!_awake) { _awake = true; Hint(); } return; }
        if (_awake) return;
        _awake = true; Cursor = Cursor.Default; Fade(1);
    }

    void Rest()
    {
        _idle.Stop();
        if (!_show && (_under.IsKeyboardFocusWithin || Bar.IsPointerOver || _tape.IsVisible || _prev.IsPointerOver || _nxt.IsPointerOver || _playerBox.IsPointerOver || _likeUp)) return;
        _awake = false; Cursor = new Cursor(StandardCursorType.None); if (_show) Anim.Run(_hint, 500, t => _hint.Opacity = 1 - t); else Fade(0);
    }
    Anim? _fade;
    void Fade(double to)
    {
        _fade?.Stop(); double a = _chrome.Opacity; _fade = Anim.Run(_chrome, to > 0 ? 180 : 500, t => _chrome.Opacity = a + (to - a) * t);
    }
    void Hint() { var a = _hint.Opacity; Anim.Run(_hint, 300, t => _hint.Opacity = a + (1 - a) * t); }

    // Cień pod przyciskami, gdy zdjęcie wchodzi pod nie: na jasnym niebie białe napisy by znikły.
    readonly Border _dim = new() { Height = 130, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Opacity = 0, Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new(Color.FromArgb(205, 0, 0, 0), 0), new(Color.FromArgb(130, 0, 0, 0), .4), new(Color.FromArgb(0, 0, 0, 0), 1) } } };
    bool _over; Anim? _overing;
    void Over(bool on)
    {
        _over = on; _overing?.Stop(); double a = _dim.Opacity, b = _under.Opacity; _under.IsHitTestVisible = !on;
        _overing = Anim.Run(_dim, 220, t => { _dim.Opacity = a + ((on ? 1 : 0) - a) * t; _under.Opacity = b + ((on ? 0 : 1) - b) * t; });
    }

    Anim? _taping; bool _tapeUp;
    void Tape(bool up)
    {
        if (up == _tapeUp) return;
        _tapeUp = up; var move = (TranslateTransform)_tape.RenderTransform!; var from = move.Y; _tape.IsVisible = true; _taping?.Stop();
        _taping = Anim.Run(_tape, 260, t => { move.Y = from + ((up ? 0 : 90) - from) * t; _playerBox.RenderTransform = new TranslateTransform { Y = (move.Y - 90) * .2 }; if (!_over && !_pinned && _foot < 67 && !_under.IsKeyboardFocusWithin) _under.Opacity = move.Y / 90; }, () => { if (!up) _tape.IsVisible = false; });
    }

    bool _pinned; Anim? _pinning;
    /// <summary>Miniatury na stałe, włączane przyciskiem. Zdjęcie robi im miejsce.</summary>
    void Pin(bool on)
    {
        if (on == _pinned) return;
        if (on && _likeUp) Similar(false);
        Wake(); _pinned = on; _minis.Classes.Set("tu", on); Tape(on); double from = _foot, to = on ? 132 : 66; _pinning?.Stop();
        _pinning = Anim.Run(_strip, 260, t => { _foot = from + (to - from) * t; var p = _photo.Pad; _photo.Pad = new Thickness(p.Left, p.Top, p.Right, _foot); _photo.InvalidateVisual(); if (!_over) _under.Opacity = 1; Under(); });
    }
    double _foot = 66;
    void Under() => _under.Margin = new Thickness(0, 0, _room, 10 + (_foot - 66) * 78 / 66); // podpis stoi nad miniaturami

    Anim? _liking;
    /// <summary>Panel z boku odsuwa zdjęcie, zamiast je zasłaniać.</summary>
    void Similar(bool up)
    {
        if (up) Pin(false); Wake(); _likeUp = up; _like.Classes.Set("tu", up); _similar.IsVisible = true; if (up) { _similar.Show(_at); Tape(false); }
        const double to0 = SimilarPane.Wide + 12; double from = _room, to = up ? SimilarPane.Wide + 12 : 0; _liking?.Stop();
        _liking = Anim.Run(_similar, 340, t =>
        {
            _room = from + (to - from) * t; _similar.Shift.X = SimilarPane.Wide + 20 - _room * (SimilarPane.Wide + 20) / (SimilarPane.Wide + 12);
            _photo.Pad = new Thickness(28 + 32 * _room / to0, 58, 28 + 32 * _room / to0 + _room, _foot); _photo.InvalidateVisual(); _nxt.Margin = new Thickness(0, 60, _room, 120); Under(); _playerBox.Margin = new Thickness(0, 0, _room, 84);
        }, () => { if (!up) _similar.IsVisible = false; }, Anim.Slow);
    }

    // ---------- chodzenie ----------

    public void Step(int by)
    {
        var to = _at + by;
        if (_show) to = (to + _items.Count) % _items.Count;
        if (to < 0 || to >= _items.Count) return;
        _at = to; Load(by);
    }
    void Jump(int to) { if (to == _at) return; var by = Math.Sign(to - _at); _at = to; Load(by); }
    public void Close() => Closed?.Invoke();

    public void TogglePause()
    {
        if (_ended) { Play(Current.FullPath, _turn); return; }
        _paused = !_paused; _film?.SetPaused(_paused);
        if (_show && _film is null) { if (_paused) _next.Stop(); else _next.Start(); }
        PlayFace();
    }
    void PlayFace() { var stop = !_paused && !_ended; ((Glyph)_play.Content!).Shape = stop ? Icons.Pause : Icons.Play; var name = stop ? "Zatrzymaj" : "Odtwórz"; AutomationProperties.SetName(_play, name); ToolTip.SetTip(_play, name); }

    void ToggleHeart() { _user.ToggleFavorite(Current); HeartFace(); var s = new ScaleTransform(); _heart.Content = _heart.Content; ((Control)_heart.Content!).RenderTransform = s; Anim.Run(_heart, 460, t => s.ScaleX = s.ScaleY = 1 + .5 * Math.Sin(Math.PI * t)); }
    void HeartFace() { var on = _user.IsFavorite(Current); ((Glyph)_heart.Content!).Shape = on ? Icons.HeartFull : Icons.Heart; _heart.Classes.Set("lubiane", on); var n = on ? "Usuń z ulubionych" : "Dodaj do ulubionych"; AutomationProperties.SetName(_heart, n); ToolTip.SetTip(_heart, n); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Source is TextBox) return;
        switch (e.Key)
        {
            case Key.M when !_show: Pin(!_pinned); break;
            case Key.P when !_show: Similar(!_likeUp); break;
            case Key.Escape: if (_likeUp) Similar(false); else if (_photo.Zoom > 1) _photo.ZoomTo(1); else Close(); break;
            case Key.Right or Key.PageDown: Step(1); break;
            case Key.Left or Key.PageUp: Step(-1); break;
            case Key.Add or Key.OemPlus: _photo.ZoomTo(_photo.Zoom * 1.5); break;
            case Key.Subtract or Key.OemMinus: _photo.ZoomTo(_photo.Zoom / 1.5); break;
            case Key.Space when _show || _film is not null || _ended: TogglePause(); break;
            default: return;
        }
        e.Handled = true;
    }

    async void Load(int by)
    {
        var turn = ++_turn; var item = Current; _next.Stop(); StopFilm(); _paused = _ended = false; _trouble.Text = "";
        _day.Text = Polish.Day(item.Taken); _count.Text = $"{_at + 1} z {_items.Count}"; _strip.Go(_at); if (_likeUp) _similar.Show(_at);
        _prev.IsVisible = _at > 0; _nxt.IsVisible = _at < _items.Count - 1; _live.IsVisible = item.MotionPath is not null && item.Kind == MediaKind.Photo; _playerBox.IsVisible = item.Kind == MediaKind.Film;
        _scrub.Value = 0; PlayFace(); HeartFace(); Words(item);
        if (by == 0) _ = 0; else if (_pictures.Ready(item) is null && !item.Broken) await Task.WhenAny(_pictures.Get(item), Task.Delay(250));

        var pic = _pictures.Ready(item) ?? (item.Broken ? null : await _pictures.Get(item));
        if (turn != _turn) return;
        _photo.Change(pic, item.Aspect, by); if (pic is not null) _glow.Take([(pic, new Rect(0, 0, 1, 1))]);
        if (pic is null && item.Kind == MediaKind.Photo) _trouble.Text = $"Nie da się otworzyć pliku {item.Name}.\nPlik zostaje w folderze nietknięty.";
        foreach (var near in new[] { _at - 1, _at + 1 }) if (_items.ElementAtOrDefault(near) is { Broken: false } n) _ = _pictures.Get(n);

        if (item.Kind == MediaKind.Film) { Play(item.FullPath, turn); return; }
        DispatcherTimer.RunOnce(() => { if (turn == _turn && !_gone) _user.MarkSeen([item]); }, TimeSpan.FromSeconds(1.5));
        if (_show) { _next.Interval = SlideTime; _next.Start(); _photo.Drift(SlideTime); }
        if (pic is null) return;
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        await Task.Delay(by == 0 ? 420 : 200); if (turn != _turn) return; // najpierw ruch, potem ciężka praca
        var large = await Pictures.Large(item, Math.Clamp((int)(Math.Max(Bounds.Width, Bounds.Height) * scale * (_show ? 1 : 1.5)), 1600, 4096));
        if (turn == _turn && large is not null && _film is null) _photo.Refine(large);
    }

    void Words(MediaItem item)
    {
        _under.Children.Clear(); var text = _user.Caption(item);
        if (_show)
        {
            var lines = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Spacing = 2 }; _slideWords.Text = text;
            if (_slideWords.Parent is Panel old) old.Children.Remove(_slideWords);
            if (text.Length > 0) lines.Children.Add(_slideWords);
            lines.Children.Add(new TextBlock { Text = Polish.Day(item.Taken), FontSize = 16, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            // Ciemna podkładka, bo pod spodem może być śnieg.
            _under.Children.Add(new Border { Child = lines, Padding = new Thickness(26, 10), CornerRadius = new CornerRadius(12), Background = Look.Brush(Color.FromArgb(120, 10, 12, 16)) });
            return;
        }
        var box = new CaptionBox(text, Colors.White, 700, 16) { Width = 700, Height = 42, HorizontalContentAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, Hint = true };
        box.Commit += t => _user.SetCaption(item, t); box.Ended += () => Focus(); _under.Children.Add(box);
    }

    // ---------- filmik ----------

    async void Play(string path, int turn)
    {
        StopFilm(true); _ended = false;
        var film = await Task.Run(() => Film.Open(path, 1920));
        if (turn != _turn) { film?.Dispose(); return; }
        StopFilm(true); // dwa szybkie kliknięcia „Pokaż ruch”
        if (film is null) { FilmTrouble(turn); return; }
        _film = film; _frame = null; _paused = false; PlayFace(); _clock.Start();
        film.Frame += () =>
        {
            if (Interlocked.Exchange(ref _pending, 1) == 1) return;
            Dispatcher.UIThread.Post(() => { _pending = 0; if (_film != film) return; _frame = film.CopyFrame(_frame); if (_frame is not null) _photo.Refine(_frame); }, DispatcherPriority.Render);
        };
        film.Failed += () => Dispatcher.UIThread.Post(() => { if (_film == film) { StopFilm(true); FilmTrouble(turn); } });
        film.Ended += () => Dispatcher.UIThread.Post(() =>
        {
            if (_film != film) return;
            if (_show) { Step(1); return; }
            StopFilm(true); _ended = Current.Kind == MediaKind.Film; if (_ended) _scrub.Value = 1; PlayFace(); Wake();
        });
        film.Play();
    }

    void FilmTrouble(int turn)
    {
        if (turn != _turn) return;
        _trouble.Text = "Nie da się odtworzyć tego filmiku."; if (_show) _next.Start();
    }

    void StopFilm(bool keepFrame = false) { _clock.Stop(); _film?.Dispose(); _film = null; if (!keepFrame) _frame = null; }
}
