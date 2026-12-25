using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Album.UI;

/// <summary>Jedno zdjęcie na całym oknie. Ten sam widok prowadzi pokaz na całym ekranie.</summary>
public sealed class Viewer : Grid
{
    readonly UserData _user; readonly Pictures _pictures; readonly IReadOnlyList<MediaItem> _items; readonly bool _show;
    readonly Panel _stage = new() { Margin = new Thickness(56, 40, 56, 0) };
    readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 20) };
    readonly StackPanel _words = new() { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(40, 14, 40, 4) };
    readonly Border _hint;
    readonly DispatcherTimer _next = new() { Interval = SlideTime };
    Button? _fav, _play;
    Film? _film; WriteableBitmap? _frame; bool _paused; int _pending;
    int _at, _turn;

    public static TimeSpan SlideTime { get; set; } = TimeSpan.FromSeconds(5);
    public event Action? Closed;
    public MediaItem Current => _items[_at];
    public bool IsShow => _show;
    public Film? Playing => _film;

    public Viewer(IReadOnlyList<MediaItem> items, int at, bool show, UserData user, Pictures pictures)
    {
        _items = items; _at = at; _show = show; _user = user; _pictures = pictures;
        RowDefinitions = new RowDefinitions("*,Auto,Auto"); Focusable = true;
        SetRow(_words, 1); SetRow(_buttons, 2);
        _hint = new Border { Background = Look.Brush(Color.Parse("#1F2E35")), CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 9), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 22, 0, 0), IsVisible = false,
            Child = new TextBlock { Text = "Klawisz Esc kończy pokaz. Spacja go zatrzymuje.", Foreground = Brushes.White, FontSize = 16 } };
        Children.Add(_stage); Children.Add(_words); Children.Add(_buttons); Children.Add(_hint);
        _next.Tick += (_, _) => Step(1);
        if (show)
        {
            Cursor = new Cursor(StandardCursorType.None); Hint();
            Point? last = null;
            PointerMoved += (_, e) => { var p = e.GetPosition(this); if (last is { } l && Math.Abs(p.X - l.X) + Math.Abs(p.Y - l.Y) > 6) Hint(); last = p; };
            PointerPressed += (_, _) => Step(1);
        }
        AttachedToVisualTree += (_, _) => { Load(); Focus(); };
        DetachedFromVisualTree += (_, _) => { _next.Stop(); _turn++; StopFilm(); };
    }

    void Hint()
    {
        _hint.IsVisible = true; Cursor = Cursor.Default;
        DispatcherTimer.RunOnce(() => { _hint.IsVisible = false; Cursor = new Cursor(StandardCursorType.None); }, TimeSpan.FromSeconds(3));
    }

    public void Step(int by)
    {
        var to = _at + by;
        if (_show) to = (to + _items.Count) % _items.Count;
        if (to < 0 || to >= _items.Count) return;
        _at = to; Load();
    }

    public void Close() => Closed?.Invoke();

    public void TogglePause()
    {
        _paused = !_paused;
        if (_film is not null) _film.SetPaused(_paused);
        if (_show && _film is null) { if (_paused) _next.Stop(); else _next.Start(); }
        if (_play is not null) _play.Content = _paused ? "Odtwarzaj" : "Zatrzymaj";
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Source is TextBox) return;
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.Right or Key.PageDown: Step(1); break;
            case Key.Left or Key.PageUp: Step(-1); break;
            case Key.Space when _show || _film is not null: TogglePause(); break;
            default: return;
        }
        e.Handled = true;
    }

    async void Load()
    {
        var turn = ++_turn; var item = Current; var month = item.Taken.Month;
        _next.Stop(); StopFilm(); _paused = false;
        Background = Look.Brush(Look.Paper(month));
        Words(item, month); Buttons(item);

        var pic = _pictures.Ready(item) ?? (item.Broken ? null : await _pictures.Get(item));
        if (turn != _turn) return;
        var view = new Image { Stretch = Stretch.Uniform, Source = pic };
        RenderOptions.SetBitmapInterpolationMode(view, BitmapInterpolationMode.HighQuality);
        Swap(new Print(view, item, month));
        if (pic is null && item.Kind == MediaKind.Photo)
            Swap(new TextBlock { Text = $"Nie da się otworzyć pliku {item.Name}.\nPlik zostaje w folderze nietknięty.", TextAlignment = TextAlignment.Center, FontSize = 18, Foreground = Look.Brush(Look.Ink(month)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });

        if (item.Kind == MediaKind.Film) { Play(item.FullPath, view, turn); return; }
        if (_show) _next.Start();
        if (pic is null) return;
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var large = await Pictures.Large(item, Math.Clamp((int)(Math.Max(Bounds.Width, Bounds.Height) * scale), 1200, 4096));
        if (turn == _turn && large is not null && _film is null) view.Source = large;
    }

    void Swap(Control c)
    {
        _stage.Children.Clear();
        if (_show && Motion.Allowed)
        {
            c.Opacity = 0;
            c.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(500) }];
            Dispatcher.UIThread.Post(() => c.Opacity = 1, DispatcherPriority.Loaded);
        }
        _stage.Children.Add(c);
    }

    async void Play(string path, Image view, int turn)
    {
        StopFilm();
        var film = await Task.Run(() => Film.Open(path, 1920));
        if (turn != _turn) { film?.Dispose(); return; }
        StopFilm(); // dwa szybkie kliknięcia „Pokaż ruch”
        if (film is null) { FilmTrouble(turn); return; }
        _film = film; _frame = null; _paused = false;
        film.Frame += () =>
        {
            if (Interlocked.Exchange(ref _pending, 1) == 1) return;
            Dispatcher.UIThread.Post(() =>
            {
                _pending = 0;
                if (_film != film) return;
                _frame = film.CopyFrame(_frame);
                if (!ReferenceEquals(view.Source, _frame)) view.Source = _frame;
                view.InvalidateVisual();
            }, DispatcherPriority.Render);
        };
        film.Failed += () => Dispatcher.UIThread.Post(() => { if (_film == film) { StopFilm(); FilmTrouble(turn); } });
        film.Ended += () => Dispatcher.UIThread.Post(() =>
        {
            if (_film != film) return;
            if (_show) { Step(1); return; }
            StopFilm(keepFrame: true); Buttons(Current);
        });
        film.Play();
        Buttons(Current);
    }

    void FilmTrouble(int turn)
    {
        if (turn != _turn) return;
        _hint.IsVisible = true; ((TextBlock)_hint.Child!).Text = "Nie da się odtworzyć tego filmiku.";
        if (_show) _next.Start(); else Buttons(Current);
    }

    void StopFilm(bool keepFrame = false) { _film?.Dispose(); _film = null; if (!keepFrame) _frame = null; }

    void Words(MediaItem item, int month)
    {
        _words.Children.Clear();
        var ink = Look.Ink(month); var text = _user.Caption(item);
        if (_show) { if (text.Length > 0) _words.Children.Add(new TextBlock { Text = text, FontFamily = Look.Hand, FontSize = 34, Foreground = Look.Brush(ink), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }); }
        else
        {
            var box = new CaptionBox(text, ink, 760, 28) { Width = 760, Height = 50, HorizontalContentAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, Hint = true };
            box.Commit += t => _user.SetCaption(item, t);
            _words.Children.Add(box);
        }
        _words.Children.Add(new TextBlock { Text = Polish.Day(item.Taken), FontSize = _show ? 18 : 15, Foreground = Look.Brush(ink), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, _show ? 26 : 8) });
    }

    void Buttons(MediaItem item)
    {
        _buttons.Children.Clear(); _play = null;
        if (_show) return;
        Add("Wróć do albumu", Close);
        Add("Poprzednie", () => Step(-1)).IsEnabled = _at > 0;
        Add("Następne", () => Step(1)).IsEnabled = _at < _items.Count - 1;
        if (item.Kind == MediaKind.Film)
            _play = _film is null ? Add("Odtwórz od nowa", Load) : Add("Zatrzymaj", TogglePause);
        else if (item.MotionPath is { } motion && _film is null)
            Add("Pokaż ruch", () => { if (_stage.Children.FirstOrDefault() is Print { Picture: var v }) Play(motion, v, _turn); });
        _fav = Add("", () => { _user.ToggleFavorite(item); Name(); });
        Name();
        void Name() { var on = _user.IsFavorite(item); _fav!.Content = on ? "Usuń z ulubionych" : "Dodaj do ulubionych"; _fav.Classes.Set("lubiane", on); }
        Button Add(string text, Action act) { var b = new Button { Content = text, Focusable = true }; b.Classes.Add("papier"); b.Click += (_, _) => act(); _buttons.Children.Add(b); return b; }
    }

    /// <summary>Duża odbitka w narożnikach na kartonie miesiąca.</summary>
    sealed class Print : Decorator
    {
        readonly double _aspect; readonly int _month;
        public Image Picture { get; }
        public Print(Image view, MediaItem item, int month)
        {
            Picture = view; Child = view; _month = month;
            _aspect = view.Source is { } s ? s.Size.Width / s.Size.Height : item.Aspect;
            HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(this, item.Name);
        }
        protected override Size MeasureOverride(Size room)
        {
            var w = Math.Min(room.Width, room.Height * _aspect); var s = new Size(w, w / _aspect);
            Child!.Measure(s); return s;
        }
        protected override Size ArrangeOverride(Size s) { Child!.Arrange(new Rect(s)); return s; }
        public override void Render(DrawingContext c)
        {
            double w = Bounds.Width, h = Bounds.Height, o = 9, l = 44;
            c.FillRectangle(Look.Brush(Color.FromArgb(60, 0, 0, 0)), new Rect(3, 5, w, h));
            var b = Look.Brush(Look.Corner(_month));
            foreach (var (x, y, dx, dy) in new[] { (-o, -o, 1, 1), (w + o, -o, -1, 1), (-o, h + o, 1, -1), (w + o, h + o, -1, -1) })
            {
                var g = new StreamGeometry();
                using (var s = g.Open()) { s.BeginFigure(new Point(x, y), true); s.LineTo(new Point(x + dx * l, y)); s.LineTo(new Point(x, y + dy * l)); s.EndFigure(true); }
                c.DrawGeometry(b, null, g);
            }
        }
    }
}
