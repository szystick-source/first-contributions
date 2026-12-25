using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Album.UI;

public sealed class MainWindow : Window
{
    readonly UserData _user; readonly Pictures _pictures;
    readonly Grid _root = new() { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
    readonly Panel _layers = new();
    readonly SpreadView _spread; readonly Timeline _time; readonly Preview _peek; readonly Glow _glow = new();
    readonly Panel _middle = new() { ClipToBounds = false };
    readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0), FontSize = 13 };
    readonly Button _whole, _loved, _show, _more, _back, _on, _size;
    readonly StackPanel _frame = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
    readonly Border _line = new() { Height = 3, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Width = 20 };
    readonly StackPanel _views, _right;
    readonly Avalonia.Controls.ThemeVariantScope _frameTheme;
    readonly TextBlock _where = new() { FontSize = 15, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
    readonly Border _note;
    Viewer? _viewer;
    Library? _library; FolderWatch? _watch;
    List<MediaItem> _all = [], _shown = [];
    bool _onlyLoved, _scanning, _again, _favDirty; WindowState _before;

    public MainWindow() : this(new UserData(UserData.DefaultDir)) { }

    public MainWindow(UserData user)
    {
        _user = user; _pictures = new Pictures(user.Dir);
        Motion.Allowed = !user.Still;
        Title = "Album"; Width = 1440; Height = 900; MinWidth = 860; MinHeight = 560;
        FontFamily = Look.Print; FontSize = 14;
        // Własny pasek tytułu i półprzezroczyste tło (Mica), tak jak w programach Windows 11.
        ExtendClientAreaToDecorationsHint = true; ExtendClientAreaChromeHints = Avalonia.Platform.ExtendClientAreaChromeHints.NoChrome; ExtendClientAreaTitleBarHeightHint = 48;
        TransparencyLevelHint = [WindowTransparencyLevel.Mica, WindowTransparencyLevel.None];
        try { Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Album/Assets/album.ico"))); } catch (Exception) { /* bez ikony też działa */ }
        ApplyTheme(false);

        _spread = new SpreadView(user, _pictures, OpenPhoto);
        _spread.Moved += OnMoved; _spread.Settled += Light;
        _spread.FavoriteChanged += () => _favDirty = true;
        _time = new Timeline(_pictures.Tones) { Margin = new Thickness(28, 0, 28, 8) }; _peek = new Preview(_pictures);
        _time.Chosen += i => { _peek.Show(-1, 0, 0, [], ""); _spread.GoTo(i); };
        _time.Hovered += (i, x) => _peek.Show(i, x + 28, _root.Bounds.Width, _spread.Pages, i < 0 ? "" : Where(_spread.Pages[i * 2], _spread.Pages.ElementAtOrDefault(i * 2 + 1)));
        _pictures.Tones.Changed += () => Dispatcher.UIThread.Post(_time.Recolour, DispatcherPriority.Background);

        _whole = Make("Album", () => ShowLoved(false)); _loved = Make("Ulubione", () => ShowLoved(true));
        foreach (var b in new[] { _whole, _loved }) b.Classes.Add("karta");
        _show = Make(With(Icons.Play, "Pokaz"), StartShow); _show.Classes.Add("glowny"); Tip(_show, "Włącz pokaz na całym ekranie (F5)", "Włącz pokaz");
        _more = Make(new Glyph(Icons.More), () => { }); Tip(_more, "Więcej"); _more.Flyout = MakeMenu();
        _back = Arrow(Icons.Left, "Poprzednia kartka", -1); _on = Arrow(Icons.Right, "Następna kartka", 1);

        // Pasek u góry: po lewej co oglądasz, po prawej co możesz zrobić, dalej okno.
        _size = Window(Icons.Max, "Maksymalizuj", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, 13);
        _frame.Children.Add(Window(Icons.Min, "Minimalizuj", () => WindowState = WindowState.Minimized, 14)); _frame.Children.Add(_size);
        var shut = Window(Icons.Close, "Zamknij", Close, 14); shut.Classes.Add("zamknij"); _frame.Children.Add(shut);
        _views = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { _whole, _loved } };
        var left = new Panel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { _views, _line } };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _show, _more }, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center }; _right = right;
        var top = new DockPanel { Height = 52, LastChildFill = true, Background = Brushes.Transparent };
        DockPanel.SetDock(left, Dock.Left); DockPanel.SetDock(right, Dock.Right);
        top.Children.Add(left); top.Children.Add(right); top.Children.Add(_status);
        Draggable(top);

        var stage = new Grid { ColumnDefinitions = new ColumnDefinitions("84,*,84") };
        Grid.SetColumnSpan(_middle, 3); Grid.SetColumn(_on, 2); _middle.Margin = new Thickness(76, 0);
        stage.Children.Add(_middle); stage.Children.Add(_back); stage.Children.Add(_on);

        _note = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 8, 8, 8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 14), IsVisible = false, BorderThickness = new Thickness(1), BoxShadow = BoxShadows.Parse("0 8 28 0 #40101828") };
        _note[!Border.BackgroundProperty] = Res("Wierzch"); _note[!Border.BorderBrushProperty] = Res("Kreska"); _note.RenderTransform = new TranslateTransform();
        _line[!Border.BackgroundProperty] = Res("SystemControlHighlightAccentBrush"); _status[!TextBlock.ForegroundProperty] = Res("Cichy");

        var head = new Panel { Children = { top, _where } };
        Grid.SetRow(stage, 1); Grid.SetRow(_time, 2); Grid.SetRow(_note, 1); Grid.SetRow(_peek, 1);
        _root.Children.Add(head); _root.Children.Add(stage); _root.Children.Add(_time); _root.Children.Add(_note); _root.Children.Add(_peek);
        _layers.Children.Add(_glow); _layers.Children.Add(_root);
        // Przyciski okna leżą nad wszystkim, także nad powiększonym zdjęciem.
        _frameTheme = new ThemeVariantScope { Child = _frame, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, ZIndex = 20 }; _layers.Children.Add(_frameTheme);
        Content = _layers;

        ActualThemeVariantChanged += (_, _) => ApplyTheme(true);
        _user.SaveFailed += m => Dispatcher.UIThread.Post(() => Note("Nie udało się zapisać podpisów i ulubionych: " + m));
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Bubble);
        PointerWheelChanged += OnWheel;
        Opened += (_, _) => { if (_user.Folder is { } f) OpenFolder(f); else Welcome(); FrameRoom(); Tint(); };
        Closing += (_, _) => { _user.Flush(); _watch?.Dispose(); _pictures.Dispose(); };
        Refresh();
    }

    public SpreadView Spread => _spread;
    public Viewer? OpenViewer => _viewer;
    public IReadOnlyList<MediaItem> Items => _all;

    // ---------- klocki ----------

    static Button Make(object content, Action act) { var b = new Button { Content = content }; b.Click += (_, _) => act(); return b; }
    static StackPanel With(Geometry icon, string text) => new() { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Glyph(icon, 16), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } } };
    static void Tip(Button b, string tip, string? name = null) { ToolTip.SetTip(b, tip); AutomationProperties.SetName(b, name ?? tip); }
    static Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension Res(string key) => new(key);
    static Button Window(Geometry icon, string name, Action act, double size) { var b = Make(new Glyph(icon, size), act); b.Classes.Add("okno"); AutomationProperties.SetName(b, name); return b; }
    Button Arrow(Geometry icon, string name, int by)
    {
        var b = Make(new Glyph(icon, 24, 24), () => _spread.GoTo(_spread.Spread + by));
        b.Classes.Add("strzalka"); if (by < 0) b.Classes.Add("wstecz"); AutomationProperties.SetName(b, name);
        b.PointerEntered += (_, _) => _spread.Peek(by); b.PointerExited += (_, _) => _spread.EndPeek(); return b;
    }

    /// <summary>Puste miejsce na pasku przesuwa okno, podwójne kliknięcie je powiększa.</summary>
    void Draggable(Control bar) => bar.PointerPressed += (_, e) =>
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.ClickCount == 2) WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; else BeginMoveDrag(e);
    };

    MenuFlyout MakeMenu()
    {
        var m = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        MenuItem Item(string text, Action act, Geometry? icon = null) { var i = new MenuItem { Header = text, Icon = icon is null ? null : new Glyph(icon, 16) }; i.Click += (_, _) => act(); return i; }
        MenuItem Theme(string text, string? value) { var i = Item(text, () => { _user.Theme = value; ApplyTheme(true); }); i.ToggleType = MenuItemToggleType.Radio; i.IsChecked = _user.Theme == value; return i; }
        var look = new MenuItem { Header = "Wygląd", Icon = new Glyph(Icons.Moon, 16), ItemsSource = new[] { Theme("Tak jak Windows", null), Theme("Jasny", "jasny"), Theme("Ciemny", "ciemny") } };
        var move = Item("Animacje", () => { _user.Still = !_user.Still; Motion.Allowed = !_user.Still; }); move.ToggleType = MenuItemToggleType.CheckBox; move.IsChecked = !_user.Still;
        m.Items.Add(Item("Zmień folder ze zdjęciami…", PickFolder, Icons.Folder)); m.Items.Add(new Separator()); m.Items.Add(look); m.Items.Add(move);
        return m;
    }

    void ApplyTheme(bool redraw)
    {
        RequestedThemeVariant = _user.Theme switch { "jasny" => Avalonia.Styling.ThemeVariant.Light, "ciemny" => Avalonia.Styling.ThemeVariant.Dark, _ => Avalonia.Styling.ThemeVariant.Default };
        Look.Dark = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
        Foreground = Look.Brush(Look.Text); Tint();
        if (redraw && _library is not null && _all.Count > 0) Rebuild(Anchor()); else if (redraw && _library is null) Welcome();
    }

    /// <summary>Gdy Windows daje tło Mica, okno tylko je przyciemnia; inaczej ma własny kolor.</summary>
    void Tint() => Background = ActualTransparencyLevel == WindowTransparencyLevel.Mica ? Look.Brush(Color.FromArgb(70, Look.Desk.R, Look.Desk.G, Look.Desk.B)) : Look.Brush(Look.Desk);

    double FrameWidth => IsExtendedIntoWindowDecorations ? 138 : 0;
    void FrameRoom() { _frame.IsVisible = IsExtendedIntoWindowDecorations && WindowState != WindowState.FullScreen; _right.Margin = new Thickness(0, 0, FrameWidth + 14, 0); }

    void Welcome() => Message("Tu będzie Twój album", "Wskaż folder, do którego wrzucasz zdjęcia z iPhone’a. Album ułoży je po kolei, a same pliki zostaną nietknięte.", "Wskaż folder");

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_root is null || _frame is null) return;
        if (e.Property == ActualTransparencyLevelProperty) Tint();
        if (e.Property == WindowStateProperty && _size is not null) { var big = WindowState == WindowState.Maximized; ((Glyph)_size.Content!).Shape = big ? Icons.Restore : Icons.Max; AutomationProperties.SetName(_size, big ? "Przywróć" : "Maksymalizuj"); FrameRoom(); }
        if (e.Property == IsExtendedIntoWindowDecorationsProperty) FrameRoom();
        if (e.Property == OffScreenMarginProperty) _layers.Margin = OffScreenMargin; // zmaksymalizowane okno Windows wystaje poza ekran
    }

    // ---------- folder ----------

    async void PickFolder()
    {
        var got = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Wskaż folder ze zdjęciami" });
        if (got.FirstOrDefault()?.TryGetLocalPath() is { } path) { _user.Folder = path; _user.LastSeen = null; OpenFolder(path); }
    }

    public void OpenFolder(string path)
    {
        _watch?.Dispose(); _all = [];
        var id = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(path.ToLowerInvariant())))[..12];
        _library = new Library(path, Path.Combine(_user.Dir, $"spis-{id}.json"));
        _watch = new FolderWatch(path, () => Dispatcher.UIThread.Post(() => Rescan(false)));
        Message("Układam zdjęcia…", "", null);
        Rescan(true);
    }

    async void Rescan(bool first)
    {
        if (_scanning) { _again = true; return; }
        if (_library is not { } lib) return;
        _scanning = true;
        try
        {
            long shown = 0;
            var r = await Task.Run(() => lib.Scan(first ? (n, of) =>
            {
                var now = Environment.TickCount64;
                if (now - Interlocked.Read(ref shown) < 100) return;
                Interlocked.Exchange(ref shown, now);
                Dispatcher.UIThread.Post(() => { if (_all.Count == 0) _status.Text = $"Układam zdjęcia: {n} z {of}"; });
            } : null));
            if (lib != _library) return;
            Take(r.Items, first);
            if (r.Unfinished) _watch?.Soon();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (lib == _library)
            {
                _all = []; _shown = []; _spread.SetPages([], 0);
                Message("Nie widzę folderu ze zdjęciami.", $"{lib.Folder}\nJeśli to dysk zewnętrzny, podłącz go. Album sam wróci. Możesz też wskazać inny folder.", "Wskaż folder");
            }
        }
        finally
        {
            _scanning = false;
            if (_again || lib != _library) { _again = false; Rescan(lib != _library); }
        }
    }

    void Take(IReadOnlyList<MediaItem> items, bool first)
    {
        if (!first && items.Count > 0 && items.SequenceEqual(_all)) return;
        var before = _all.Select(i => i.Key).ToHashSet(); var hadAny = _all.Count > 0;
        _all = [.. items];
        var fresh = hadAny ? items.Where(i => !before.Contains(i.Key)).ToList() : [];
        Rebuild(hadAny ? Anchor() : items.FirstOrDefault(i => i.Key == _user.LastSeen) ?? items.LastOrDefault());
        if (!hadAny) _spread.Arrive();
        _pictures.FillInBackground(items);
        if (items.Any(i => i.Kind == MediaKind.Film || i.MotionPath is not null)) Film.WarmUp();
        if (first) RequestAnimationFrame(_ => SpreadView.Measure($"album otwarty: {items.Count} pozycji, {(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalSeconds:0.00} s od uruchomienia"));
        if (fresh.Count > 0)
            Note("Doszło " + Polish.Contents(fresh.Count(i => i.Kind == MediaKind.Photo), fresh.Count(i => i.Kind == MediaKind.Film)) + ".",
                "Pokaż", () => { if (_onlyLoved) ShowLoved(false); _spread.GoTo(_spread.SpreadOf(fresh[0])); });
    }

    MediaItem? Anchor() => (_spread.LeftPage ?? _spread.RightPage)?.Photos[0].Item;

    // ---------- album ----------

    void ShowLoved(bool only)
    {
        if (_onlyLoved == only && !_favDirty) return;
        var at = Anchor(); _onlyLoved = only; Rebuild(at); _spread.Arrive();
    }

    void Rebuild(MediaItem? near)
    {
        _favDirty = false;
        _shown = _onlyLoved ? _all.Where(_user.IsFavorite).ToList() : _all;
        var pages = Paginator.Build(_shown);
        var was = _spread.Spread;
        _spread.SetPages(pages, 0);
        var to = near is null ? -1 : _spread.SpreadOf(near);
        if (to < 0 && near is not null) to = Math.Max(0, pages.FindLastIndex(p => p.Photos[0].Item.Taken <= near.Taken)) / 2; // zdjęcie zniknęło: najbliższe w czasie
        _spread.SetPages(pages, to < 0 ? was : to); _time.SetPages(pages); _time.Place(_spread.Spread);

        if (_all.Count == 0) { if (_library is not null) Message("Ten folder jest jeszcze pusty.", $"{_library.Folder}\nWrzuć tu zdjęcia, a za chwilę same pojawią się na kartkach.", "Wskaż inny folder"); }
        else if (_shown.Count == 0) Message("Nie masz jeszcze ulubionych.", "Kliknij serduszko pod zdjęciem, a trafi na te kartki.", null);
        else Stage(new Viewbox { Child = Detach(_spread), ClipToBounds = false });
        Refresh();
    }

    static Control Detach(Control c) { if (c.Parent is Viewbox v) v.Child = null; return c; }
    void Stage(Control c) { _middle.Children.Clear(); _middle.Children.Add(c); }

    void OnMoved()
    {
        if (Anchor() is { } a) _user.LastSeen = a.Key;
        _time.Place(_spread.Spread);
        Refresh();
        KeepFocus();
    }

    /// <summary>Po przewróceniu znika kliknięty miesiąc albo zdjęcie; strzałki mają działać dalej.</summary>
    void KeepFocus() => Dispatcher.UIThread.Post(() =>
    {
        if (_viewer is null && FocusManager?.GetFocusedElement() is not Control { IsEffectivelyVisible: true }) _spread.Focus();
    });

    int _lit;
    /// <summary>Tło bierze kolory z widocznych zdjęć, gdy tylko się wczytają.</summary>
    async void Light()
    {
        var turn = ++_lit; var got = new List<(Avalonia.Media.Imaging.Bitmap, Rect)>();
        foreach (var (page, x) in new[] { (_spread.LeftPage, 0.0), (_spread.RightPage, .5) })
            foreach (var p in page?.Photos ?? [])
            {
                var pic = p.Item.Broken ? null : await _pictures.Get(p.Item);
                if (turn != _lit) return;
                if (pic is not null) got.Add((pic, new Rect(x + p.X / Paginator.PageW / 2, p.Y / Paginator.PageH, p.W / Paginator.PageW / 2, p.H / Paginator.PageH)));
            }
        _glow.Take(got);
    }

    void Refresh()
    {
        var any = _shown.Count > 0;
        _whole.Classes.Set("tu", !_onlyLoved); _loved.Classes.Set("tu", _onlyLoved);
        _views.IsVisible = _line.IsVisible = _show.IsVisible = _all.Count > 0;
        _show.IsEnabled = any; _time.IsVisible = any;
        _back.IsVisible = _on.IsVisible = any;
        _back.IsEnabled = _spread.Spread > 0; _on.IsEnabled = _spread.Spread < _spread.SpreadCount - 1;
        if (_all.Count > 0 || _library is null) _status.Text = any ? Polish.Contents(_shown.Count(i => i.Kind == MediaKind.Photo), _shown.Count(i => i.Kind == MediaKind.Film)) : "";
        _where.Text = any ? Where(_spread.LeftPage, _spread.RightPage) : "";
        Dispatcher.UIThread.Post(Underline, DispatcherPriority.Loaded);
    }

    /// <summary>Jaki to czas: „Lipiec 2023” albo „Lipiec i sierpień 2023”.</summary>
    static string Where(AlbumPage? l, AlbumPage? r)
    {
        l ??= r; r ??= l; if (l is null) return "";
        if (l.Year == r!.Year && l.Month == r.Month) return Polish.MonthTitle(l.Year, l.Month);
        var end = $"{Polish.Months[r.Month - 1]} {r.Year}"; var start = Polish.MonthTitle(l.Year, l.Month);
        return (l.Year == r.Year ? start[..^5] : start) + " i " + end;
    }

    Anim? _lining; (double X, double W) _lineAt;
    void Underline()
    {
        var b = _onlyLoved ? _loved : _whole; if (b.Bounds.Width < 1) return;
        var from = _lineAt; var to = (X: b.Bounds.X + b.Bounds.Width / 2 - 10, W: 20.0);
        if (from == to) return;
        _lining?.Stop();
        void Set(double x, double w) { _lineAt = (x, w); _line.Margin = new Thickness(x, 0, 0, 0); _line.Width = w; }
        if (from.W == 0) Set(to.X, to.W); else _lining = Anim.Run(_line, 320, t => Set(from.X + (to.X - from.X) * t, from.W + (to.W - from.W) * t + 30 * Math.Sin(Math.PI * t)));
    }

    // ---------- duże zdjęcie i pokaz ----------

    void OpenPhoto(MediaItem item) => OpenViewerAt(item, false);

    void StartShow() { if (Anchor() is { } a) OpenViewerAt(a, true); }

    void OpenViewerAt(MediaItem item, bool show)
    {
        var list = _shown.ToList(); var at = list.FindIndex(i => i.Key == item.Key);
        if (at < 0) return;
        var old = _viewer; var from = show ? null : CardPlace(item);
        _viewer = new Viewer(list, at, show, _user, _pictures, from, FrameWidth);
        _viewer.Closed += CloseViewer; _viewer.ShowWanted += () => { if (_viewer is { } v) OpenViewerAt(v.Current, true); };
        Draggable(_viewer.Bar);
        if (show) { _before = WindowState; WindowState = WindowState.FullScreen; }
        _layers.Children.Add(_viewer); _frameTheme.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        if (old is not null) _layers.Children.Remove(old);
        if (from is not null) _spread.CardOf(item)!.Face.Opacity = 0; // to ono właśnie poleciało na środek
    }

    Rect? CardPlace(MediaItem i)
    {
        if (_spread.CardOf(i)?.Face is not { } f || f.TransformToVisual(_layers) is not { } m) return null;
        return new Rect(f.Bounds.Size).TransformToAABB(m);
    }

    void CloseViewer()
    {
        if (_viewer is not { } v) return;
        _viewer = null; _frameTheme.RequestedThemeVariant = null;
        if (v.IsShow) WindowState = _before == WindowState.FullScreen ? WindowState.Normal : _before;
        Rebuild(v.Current); KeepFocus(); // podpis lub serduszko mogły się zmienić
        UpdateLayout();
        // Zdjęcie leci z powrotem na swoje miejsce; na kartce pojawia się, gdy doleci.
        var card = _spread.CardOf(v.Current); var to = v.IsShow ? null : CardPlace(v.Current);
        if (card is not null && to is not null) card.Face.Opacity = 0;
        v.Leave(to, () => { _layers.Children.Remove(v); if (card is not null) card.Face.Opacity = 1; });
    }

    // ---------- komunikaty ----------

    void Message(string title, string text, string? button)
    {
        // Pusta kartka albumu zamiast okienka: to samo miejsce, w którym będą zdjęcia.
        var words = new StackPanel { Spacing = 14, Width = 440, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        words.Children.Add(new TextBlock { Text = title.TrimEnd('.'), FontWeight = FontWeight.SemiBold, FontSize = 32, Foreground = Look.Brush(Look.Text), TextWrapping = TextWrapping.Wrap });
        if (text.Length > 0) words.Children.Add(new TextBlock { Text = text, FontSize = 16, LineHeight = 24, Foreground = Look.Brush(Look.Soft), TextWrapping = TextWrapping.Wrap });
        if (button is not null) { var b = Make(With(Icons.Folder, button), PickFolder); AutomationProperties.SetName(b, button); b.Classes.Add("glowny"); b.Margin = new Thickness(0, 10, 0, 0); words.Children.Add(b); }
        var page = new Border { Child = words, Width = 640, Height = 400, CornerRadius = new CornerRadius(12), Background = Look.Brush(Look.Page), BoxShadow = BoxShadows.Parse("0 14 40 0 #30101828"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        Stage(page); Enter(page, 0);
    }

    /// <summary>Wejście: element podnosi się na swoje miejsce.</summary>
    static void Enter(Control c, double delay)
    {
        var move = new TranslateTransform { Y = 24 }; c.RenderTransform = move; c.Opacity = 0;
        Dispatcher.UIThread.Post(() => Anim.Run(c, 460, t => { move.Y = 24 * (1 - t); c.Opacity = t; }, null, Anim.Out, delay), DispatcherPriority.Loaded);
    }

    int _noteId;
    void Note(string text, string? action = null, Action? act = null)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { new TextBlock { Text = text, Margin = new Thickness(0, 6, 8, 6), VerticalAlignment = VerticalAlignment.Center } } };
        if (action is not null) { var b = Make(action, () => { HideNote(); act!(); }); b.Classes.Add("glowny"); line.Children.Add(b); }
        _note.Child = line; _note.IsVisible = true; var move = (TranslateTransform)_note.RenderTransform!;
        Anim.Run(_note, 420, t => { move.Y = 60 * (1 - t); _note.Opacity = Math.Clamp(t, 0, 1); }, null, Anim.Spring);
        var id = ++_noteId;
        DispatcherTimer.RunOnce(() => { if (id == _noteId) HideNote(); }, TimeSpan.FromSeconds(12));
    }
    void HideNote() { var move = (TranslateTransform)_note.RenderTransform!; Anim.Run(_note, 220, t => { move.Y = 40 * t; _note.Opacity = 1 - t; }, () => _note.IsVisible = false); }

    // ---------- klawisze i kółko ----------

    void OnKey(object? s, KeyEventArgs e)
    {
        if (_viewer is not null || e.Handled || e.Source is TextBox) return;
        switch (e.Key)
        {
            case Key.Right or Key.PageDown: _spread.GoTo(_spread.Spread + 1); break;
            case Key.Left or Key.PageUp: _spread.GoTo(_spread.Spread - 1); break;
            case Key.Home: _spread.GoTo(0); break;
            case Key.End: _spread.GoTo(_spread.SpreadCount - 1); break;
            case Key.F5 or Key.F11: if (_shown.Count > 0) StartShow(); break;
            default: return;
        }
        e.Handled = true;
    }

    double _wheel; long _wheelAt;
    void OnWheel(object? s, PointerWheelEventArgs e)
    {
        if (_viewer is not null) return;
        var now = Environment.TickCount64;
        if (now - _wheelAt > 400) _wheel = 0;
        _wheelAt = now; _wheel += e.Delta.Y + e.Delta.X;
        if (Math.Abs(_wheel) < 1) return;
        _spread.GoTo(_spread.Spread + (_wheel < 0 ? 1 : -1)); _wheel = 0;
    }
}
