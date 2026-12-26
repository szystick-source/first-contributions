using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
    readonly Panel _layers = new();
    readonly Grid _root = new() { RowDefinitions = new RowDefinitions("44,*"), ColumnDefinitions = new ColumnDefinitions("Auto,*") };
    readonly PagesView _view; readonly Timeline _time; readonly Preview _peek;
    readonly Panel _middle = new();
    readonly TextBlock _title = new() { FontSize = 28, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }, _status = new() { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 9, 0, 0) };
    enum View { All, Loved, Forgotten }
    readonly Button _whole, _loved, _old, _show, _more, _back, _on, _size;
    readonly StackPanel _frame = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
    readonly ThemeVariantScope _frameTheme;
    // Pasek z boku: widoki, lata, ustawienia.
    readonly Panel _nav = new(); readonly StackPanel _views = new() { Spacing = 4 }, _years = new() { Spacing = 2 }; readonly ScrollViewer _yearsBox; readonly TextBlock _yearsName;
    readonly Border _pill = new() { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
    readonly Border _surface;
    readonly Border _note;
    Viewer? _viewer;
    Library? _library; FolderWatch? _watch;
    List<MediaItem> _all = [], _shown = [];
    View _what; bool _scanning, _again, _favDirty; WindowState _before;

    public MainWindow() : this(new UserData(UserData.DefaultDir)) { }

    public MainWindow(UserData user)
    {
        _user = user; _pictures = new Pictures(user.Dir);
        Motion.Allowed = !user.Still;
        Title = "Album"; Width = 1440; Height = 900; MinWidth = 860; MinHeight = 560;
        FontFamily = Look.Print; FontSize = 14;
        // Własny pasek tytułu i półprzezroczyste tło (Mica), tak jak w programach Windows 11.
        ExtendClientAreaToDecorationsHint = true; ExtendClientAreaChromeHints = Avalonia.Platform.ExtendClientAreaChromeHints.NoChrome; ExtendClientAreaTitleBarHeightHint = 44;
        TransparencyLevelHint = [WindowTransparencyLevel.Mica, WindowTransparencyLevel.None];
        try { Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Album/Assets/album.ico"))); } catch (Exception) { /* bez ikony też działa */ }

        _view = new PagesView(user, _pictures, OpenPhoto);
        _view.Moved += OnMoved; _view.FavoriteChanged += () => _favDirty = true; _middle.SizeChanged += (_, _) => OnResized();
        _time = new Timeline(_pictures.Tones) { Margin = new Thickness(Side, 6, Side, 8) }; _peek = new Preview(_pictures);
        _time.Chosen += i => { _peek.Show(-1, 0, 0, [], ""); _view.GoTo(i); };
        _time.Hovered += (i, x) => _peek.Show(i, x + Side, _surface!.Bounds.Width, _view.Pages, i < 0 ? "" : Polish.MonthTitle(_view.Pages[i].Year, _view.Pages[i].Month));
        _pictures.Tones.Changed += () => Dispatcher.UIThread.Post(_time.Recolour, DispatcherPriority.Background);

        // Okno: ikona i nazwa po lewej, przyciski systemowe po prawej.
        _size = Window(Icons.Max, "Maksymalizuj", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, 13);
        _frame.Children.Add(Window(Icons.Min, "Minimalizuj", () => WindowState = WindowState.Minimized, 14)); _frame.Children.Add(_size);
        var shut = Window(Icons.Close, "Zamknij", Close, 14); shut.Classes.Add("zamknij"); _frame.Children.Add(shut);
        var bar = new Panel { Background = Brushes.Transparent, Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(20, 0), IsHitTestVisible = false, Children = {
            new Image { Source = SmallIcon(), Width = 18, Height = 18 }, new TextBlock { Text = "Album", FontSize = 12, VerticalAlignment = VerticalAlignment.Center } } } } };
        Draggable(bar); Grid.SetColumnSpan(bar, 2);

        _whole = Nav(Icons.Pictures, "Wszystkie zdjęcia", () => Open(View.All)); _loved = Nav(Icons.Heart, "Ulubione", () => Open(View.Loved)); _old = Nav(Icons.Forgotten, "Dawno niewidziane", () => Open(View.Forgotten));
        _views.Children.Add(_whole); _views.Children.Add(_loved); _views.Children.Add(_old);
        _yearsName = new TextBlock { Text = "Lata", FontWeight = FontWeight.SemiBold, Margin = new Thickness(14, 18, 0, 8) };
        _yearsBox = new ScrollViewer { Content = _years, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        _more = Nav(Icons.Settings, "Ustawienia", () => { }); _more.Flyout = MakeMenu();
        var column = new DockPanel { Margin = new Thickness(6, 2, 6, 8) };
        DockPanel.SetDock(_views, Dock.Top); DockPanel.SetDock(_yearsName, Dock.Top); DockPanel.SetDock(_more, Dock.Bottom);
        column.Children.Add(_more); column.Children.Add(_views); column.Children.Add(_yearsName); column.Children.Add(_yearsBox);
        _pill[!Border.BackgroundProperty] = Res("SystemControlHighlightAccentBrush"); _pill.Margin = new Thickness(6, 12, 0, 0);
        _nav.Children.Add(column); _nav.Children.Add(_pill); Grid.SetRow(_nav, 1);

        // Treść: jedna gładka powierzchnia z tytułem, stroną zdjęć i osią czasu.
        _show = Make(With(Icons.Play, "Pokaz"), StartShow); _show.Classes.Add("glowny"); Tip(_show, "Włącz pokaz na całym ekranie (F5)", "Włącz pokaz"); _show.VerticalAlignment = VerticalAlignment.Center;
        var head = new DockPanel { Height = 72, Margin = new Thickness(Side, 4, Side, 0) }; DockPanel.SetDock(_show, Dock.Right);
        head.Children.Add(_show); head.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { _title, _status } }); _title.RenderTransform = new TranslateTransform();
        _back = Arrow(Icons.Left, "Poprzednia strona", -1); _on = Arrow(Icons.Right, "Następna strona", 1);
        _middle.Margin = new Thickness(Side, 0);
        var stage = new Panel { ClipToBounds = true, Children = { _middle, _back, _on } };

        _note = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 8, 8, 8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 14), IsVisible = false, BorderThickness = new Thickness(1), BoxShadow = BoxShadows.Parse("0 8 24 0 #38000000") };
        _note[!Border.BackgroundProperty] = Res("Wierzch"); _note[!Border.BorderBrushProperty] = Res("Kreska"); _note.RenderTransform = new TranslateTransform();
        _status[!TextBlock.ForegroundProperty] = Res("Cichy");

        var inside = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(stage, 1); Grid.SetRow(_time, 2); Grid.SetRow(_note, 1); Grid.SetRow(_peek, 1);
        inside.Children.Add(head); inside.Children.Add(stage); inside.Children.Add(_time); inside.Children.Add(_note); inside.Children.Add(_peek);
        _surface = new Border { Child = inside, CornerRadius = new CornerRadius(8, 0, 0, 0), BorderThickness = new Thickness(1, 1, 0, 0) };
        _surface[!Border.BackgroundProperty] = Res("Warstwa"); _surface[!Border.BorderBrushProperty] = Res("Kreska"); Grid.SetRow(_surface, 1); Grid.SetColumn(_surface, 1);

        _root.Children.Add(bar); _root.Children.Add(_nav); _root.Children.Add(_surface);
        _layers.Children.Add(_root);
        // Przyciski okna leżą nad wszystkim, także nad powiększonym zdjęciem.
        _frameTheme = new ThemeVariantScope { Child = _frame, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, ZIndex = 20 }; _layers.Children.Add(_frameTheme);
        ApplyTheme(false); Content = _layers;

        ActualThemeVariantChanged += (_, _) => ApplyTheme(true);
        _user.SaveFailed += m => Dispatcher.UIThread.Post(() => Note("Nie udało się zapisać podpisów i ulubionych: " + m));
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Bubble);
        PointerWheelChanged += OnWheel; SizeChanged += (_, _) => Fold();
        Opened += (_, _) => { if (_user.Folder is { } f) OpenFolder(f); else Welcome(); FrameRoom(); Tint(); };
        Closing += (_, _) => { _user.Flush(); _watch?.Dispose(); _pictures.Dispose(); };
        Fold(); Refresh();
    }

    const double Side = 60;
    static Avalonia.Media.Imaging.Bitmap? SmallIcon() { try { return new(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Album/Assets/album.ico"))); } catch (Exception) { return null; } }

    /// <summary>Pozycja paska z boku: ikona i nazwa.</summary>
    static Button Nav(Geometry icon, string name, Action act)
    {
        var b = Make(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { new Glyph(icon, 18), new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } } }, act);
        b.Classes.Add("nawig"); AutomationProperties.SetName(b, name); return b;
    }

    /// <summary>W wąskim oknie pasek z boku zwija się do samych ikon.</summary>
    void Fold()
    {
        var wide = (double.IsNaN(ClientSize.Width) || ClientSize.Width < 1 ? Width : ClientSize.Width) >= 1080; _nav.Width = wide ? 232 : 56;
        foreach (var b in new[] { _whole, _loved, _old, _more }) { ((StackPanel)b.Content!).Children[1].IsVisible = wide; ToolTip.SetTip(b, wide ? null : AutomationProperties.GetName(b)); }
        _yearsName.IsVisible = _yearsBox.IsVisible = wide && _shown.Count > 0 && _what != View.Forgotten;
    }

    public PagesView Gallery => _view;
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
        var b = Make(new Glyph(icon, 20, 24), () => _view.GoTo(_view.At + by)); b.Width = Side; b.HorizontalAlignment = by < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        b.Classes.Add("strzalka"); if (by < 0) b.Classes.Add("wstecz"); b.HorizontalAlignment = by < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right; AutomationProperties.SetName(b, name); return b;
    }

    /// <summary>Puste miejsce na pasku przesuwa okno, podwójne kliknięcie je powiększa.</summary>
    void Draggable(Control bar) => bar.PointerPressed += (_, e) =>
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.ClickCount == 2) WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; else BeginMoveDrag(e);
    };

    MenuFlyout MakeMenu()
    {
        var m = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedLeft };
        MenuItem Item(string text, Action act, Geometry? icon = null) { var i = new MenuItem { Header = text, Icon = icon is null ? null : new Glyph(icon, 16) }; i.Click += (_, _) => act(); return i; }
        MenuItem Theme(string text, string? value) { var i = Item(text, () => { _user.Theme = value; ApplyTheme(true); }); i.ToggleType = MenuItemToggleType.Radio; i.IsChecked = (_user.Theme == "ciemny" ? null : _user.Theme) == value; return i; }
        var look = new MenuItem { Header = "Wygląd", Icon = new Glyph(Icons.Moon, 16), ItemsSource = new[] { Theme("Ciemny", null), Theme("Jasny", "jasny"), Theme("Tak jak Windows", "windows") } };
        var move = Item("Animacje", () => { _user.Still = !_user.Still; Motion.Allowed = !_user.Still; }); move.ToggleType = MenuItemToggleType.CheckBox; move.IsChecked = !_user.Still;
        m.Items.Add(Item("Zmień folder ze zdjęciami…", PickFolder, Icons.Folder)); m.Items.Add(new Separator()); m.Items.Add(look); m.Items.Add(move);
        return m;
    }

    void ApplyTheme(bool redraw)
    {
        RequestedThemeVariant = _user.Theme switch { "jasny" => Avalonia.Styling.ThemeVariant.Light, "windows" => Avalonia.Styling.ThemeVariant.Default, _ => Avalonia.Styling.ThemeVariant.Dark };
        Look.Dark = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
        Foreground = Look.Brush(Look.Text); Tint();
        if (redraw && _library is not null && _all.Count > 0) Rebuild(Anchor()); else if (redraw && _library is null) Welcome();
    }

    /// <summary>Gdy Windows daje tło Mica, okno go nie zasłania; inaczej ma własny kolor.</summary>
    void Tint() => Background = ActualTransparencyLevel == WindowTransparencyLevel.Mica ? Brushes.Transparent : Look.Brush(Look.Desk);

    double FrameWidth => IsExtendedIntoWindowDecorations ? 138 : 0;
    void FrameRoom() => _frame.IsVisible = IsExtendedIntoWindowDecorations && WindowState != WindowState.FullScreen;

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
                _all = []; _shown = []; _view.SetPages([], 0);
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
        if (!hadAny) _view.Arrive();
        _pictures.FillInBackground(items);
        if (items.Any(i => i.Kind == MediaKind.Film || i.MotionPath is not null)) Film.WarmUp();
        if (first) RequestAnimationFrame(_ => PagesView.Measure($"album otwarty: {items.Count} pozycji, {(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalSeconds:0.00} s od uruchomienia"));
        if (fresh.Count > 0)
            Note("Doszło " + Polish.Contents(fresh.Count(i => i.Kind == MediaKind.Photo), fresh.Count(i => i.Kind == MediaKind.Film)) + ".",
                "Pokaż", () => { if (_what != View.All) Open(View.All); _view.GoTo(_view.PageOf(fresh[0])); });
    }

    MediaItem? Anchor() => _view.Page?.Photos[0].Item;

    // ---------- album ----------

    List<MediaItem> _forgotten = []; MediaItem? _was;
    void Open(View what)
    {
        if (_what == what && !_favDirty && what != View.Forgotten) return;
        // Powrót z „Dawno niewidzianych” prowadzi tam, gdzie się było.
        var at = _what == View.Forgotten ? _was : Anchor(); if (_what != View.Forgotten) _was = at;
        if (what == View.Forgotten) { _forgotten = _user.Forgotten(_all); at = null; }
        _what = what; if (at is null) _view.SetPages([], 0); Rebuild(at); _view.Arrive();
    }

    int _looking;
    /// <summary>Strona, na której ktoś się zatrzymał, liczy się jako obejrzana. Przelot się nie liczy.</summary>
    void Looked()
    {
        var turn = ++_looking; if (_view.Page is not { } page) return;
        DispatcherTimer.RunOnce(() => { if (turn == _looking && IsActive && _view.Page == page) _user.MarkSeen(page.Photos.Select(p => p.Item)); }, TimeSpan.FromSeconds(3));
    }

    void Rebuild(MediaItem? near)
    {
        _favDirty = false; _resize?.Stop();
        _shown = _what switch { View.Loved => _all.Where(_user.IsFavorite).ToList(), View.Forgotten => _forgotten.Select(i => _all.FirstOrDefault(a => a.Key == i.Key)).OfType<MediaItem>().ToList(), _ => _all };
        // Strona ma dokładnie rozmiar miejsca w oknie.
        var room = _middle.Bounds.Size; _laid = room;
        var pages = room.Width < 10 ? Paginator.Build(_shown, months: _what != View.Forgotten) : Paginator.Build(_shown, Math.Floor(room.Width), Math.Floor(room.Height), _what != View.Forgotten);
        var to = near is null ? -1 : pages.FindIndex(p => p.Photos.Any(x => x.Item.Key == near.Key));
        if (to < 0 && near is not null) to = Math.Max(0, pages.FindLastIndex(p => p.Photos[0].Item.Taken <= near.Taken)); // zdjęcie zniknęło: najbliższe w czasie
        _view.SetPages(pages, to < 0 ? _view.At : to); _time.SetPages(pages); _time.Place(_view.At); Years();

        if (_all.Count == 0) { if (_library is not null) Message("Ten folder jest jeszcze pusty", $"{_library.Folder}\nWrzuć tu zdjęcia, a za chwilę same się pojawią.", "Wskaż inny folder"); }
        else if (_shown.Count == 0 && _what == View.Forgotten) Message("Wszystko widziane niedawno", "Każde zdjęcie było oglądane w ostatnim tygodniu. Zajrzyj tu za kilka dni.", null);
        else if (_shown.Count == 0) Message("Nie masz jeszcze ulubionych", "Kliknij serduszko na zdjęciu, a pojawi się tutaj.", null);
        else if (_view.Parent is null) { _middle.Children.Clear(); _middle.Children.Add(_view); }
        Refresh();
    }

    Size _laid; DispatcherTimer? _resize;
    /// <summary>Po zmianie rozmiaru okna zdjęcia układają się na nowo, gdy ręka puści krawędź.</summary>
    void OnResized()
    {
        if (_shown.Count == 0 || _middle.Bounds.Width < 10 || _middle.Bounds.Size == _laid) return;
        if (_resize is null) { _resize = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) }; _resize.Tick += (_, _) => { _resize.Stop(); if (_middle.Bounds.Size != _laid) Rebuild(Anchor()); }; }
        _resize.Stop(); _resize.Start();
    }

    void Years()
    {
        _years.Children.Clear();
        foreach (var y in _shown.GroupBy(i => i.Taken.Year).OrderByDescending(g => g.Key))
        {
            var many = new TextBlock { Text = y.Count().ToString(), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center }; many[!TextBlock.ForegroundProperty] = Res("Cichy");
            var b = Make(new Panel { Children = { new TextBlock { Text = y.Key.ToString(), VerticalAlignment = VerticalAlignment.Center }, many } }, () => _view.GoTo(_view.PageOf(y.Key, null)));
            b.Classes.Add("nawig"); b.Classes.Add("rok"); b.Tag = y.Key; AutomationProperties.SetName(b, $"Rok {y.Key}"); _years.Children.Add(b);
        }
        Fold();
    }

    void OnMoved()
    {
        if (_what != View.Forgotten && Anchor() is { } a) _user.LastSeen = a.Key;
        _time.Place(_view.At); Refresh(); KeepFocus(); Looked();
    }

    /// <summary>Po zmianie strony znika kliknięte zdjęcie; strzałki mają działać dalej.</summary>
    void KeepFocus() => Dispatcher.UIThread.Post(() =>
    {
        if (_viewer is null && FocusManager?.GetFocusedElement() is not Control { IsEffectivelyVisible: true }) _view.Focus();
    });

    void Refresh()
    {
        var any = _shown.Count > 0; var page = _view.Page;
        _whole.Classes.Set("tu", _what == View.All); _loved.Classes.Set("tu", _what == View.Loved); _old.Classes.Set("tu", _what == View.Forgotten);
        _views.IsVisible = _pill.IsVisible = _show.IsVisible = _all.Count > 0;
        _show.IsEnabled = any; _time.IsVisible = any && _what != View.Forgotten; _middle.Margin = new Thickness(Side, 0, Side, _time.IsVisible ? 0 : 32); _back.IsVisible = _on.IsVisible = any && _view.Count > 1;
        _back.IsEnabled = _view.At > 0; _on.IsEnabled = _view.At < _view.Count - 1;
        foreach (var b in _years.Children.OfType<Button>()) b.Classes.Set("tu", page is not null && Equals(b.Tag, page.Year));
        if (_all.Count > 0 || _library is null) _status.Text = !any || page is null ? "" : _what == View.Forgotten ? $"{Polish.Contents(_shown.Count, 0)} z lat {_shown.Min(i => i.Taken.Year)}–{_shown.Max(i => i.Taken.Year)}" : InMonth(page);
        Headline(_what == View.Forgotten ? "Dawno niewidziane" : any && page is not null ? Polish.MonthTitle(page.Year, page.Month) : _what == View.Loved ? "Ulubione" : "");
        Dispatcher.UIThread.Post(MovePill, DispatcherPriority.Loaded);
    }

    string InMonth(AlbumPage p)
    {
        int photos = 0, films = 0; foreach (var i in _shown) if (i.Taken.Year == p.Year && i.Taken.Month == p.Month) { if (i.Kind == MediaKind.Film) films++; else photos++; }
        return Polish.Contents(photos, films);
    }

    Anim? _titling;
    /// <summary>Nowy miesiąc wjeżdża na miejsce starego.</summary>
    void Headline(string text)
    {
        if (_title.Text == text) return;
        var move = (TranslateTransform)_title.RenderTransform!; _title.Text = text; _titling?.Stop();
        _titling = Anim.Run(_title, 360, t => { move.Y = 14 * (1 - t); _title.Opacity = _status.Opacity = t; }, null, Anim.Slow);
    }

    Anim? _pilling; double _pillAt = -1;
    /// <summary>Kreska przy wybranym widoku rozciąga się w drodze, jak w Windows 11.</summary>
    void MovePill()
    {
        var b = _what switch { View.Loved => _loved, View.Forgotten => _old, _ => _whole }; if (b.Bounds.Height < 1 || b.TranslatePoint(default, _nav) is not { } p) return;
        double from = _pillAt, to = p.Y + (b.Bounds.Height - 16) / 2; if (from == to) return;
        void Set(double y, double h) { _pillAt = y; _pill.Margin = new Thickness(6, y, 0, 0); _pill.Height = h; }
        _pilling?.Stop(); if (from < 0) { Set(to, 16); return; }
        _pilling = Anim.Run(_pill, 300, t => { var stretch = 18 * Math.Sin(Math.PI * t); Set(from + (to - from) * t - stretch / 2, 16 + stretch); _pillAt = from + (to - from) * t; });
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
        // Zdjęcie na stronie znika dopiero w chwili, gdy rusza to duże. Wcześniej mignęłaby pusta dziura.
        var mine = _viewer; if (from is not null) Dispatcher.UIThread.Post(() => { if (_viewer == mine && _view.CardOf(item) is { } card) card.Face.Opacity = 0; }, DispatcherPriority.Loaded);
    }

    Rect? CardPlace(MediaItem i)
    {
        if (_view.CardOf(i)?.Face is not { } f || f.TransformToVisual(_layers) is not { } m) return null;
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
        var card = _view.CardOf(v.Current); var to = v.IsShow ? null : CardPlace(v.Current);
        if (card is not null && to is not null) card.Face.Opacity = 0;
        v.Leave(to, () => { _layers.Children.Remove(v); if (card is not null) card.Face.Opacity = 1; });
    }

    // ---------- komunikaty ----------

    void Message(string title, string text, string? button)
    {
        var words = new StackPanel { Spacing = 10, MaxWidth = 460, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 60) };
        var sign = new Glyph(Icons.Pictures, 52); var tint = new ContentControl { Content = sign, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) }; tint[!TemplatedControl.ForegroundProperty] = Res("SystemControlHighlightAccentBrush"); words.Children.Add(tint);
        words.Children.Add(new TextBlock { Text = title.TrimEnd('.'), FontWeight = FontWeight.SemiBold, FontSize = 24, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
        if (text.Length > 0) { var t = new TextBlock { Text = text, LineHeight = 21, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }; t[!TextBlock.ForegroundProperty] = Res("Cichy"); words.Children.Add(t); }
        if (button is not null) { var b = Make(With(Icons.Folder, button), PickFolder); AutomationProperties.SetName(b, button); b.Classes.Add("glowny"); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 12, 0, 0); words.Children.Add(b); }
        _middle.Children.Clear(); _middle.Children.Add(words); Enter(words, 0);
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
            case Key.Right or Key.PageDown: _view.GoTo(_view.At + 1); break;
            case Key.Left or Key.PageUp: _view.GoTo(_view.At - 1); break;
            case Key.Home: _view.GoTo(0); break;
            case Key.End: _view.GoTo(_view.Count - 1); break;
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
        _view.GoTo(_view.At + (_wheel < 0 ? 1 : -1)); _wheel = 0;
    }
}
