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
    readonly SpreadView _spread;
    readonly Panel _middle = new();
    readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0), FontSize = 15 };
    readonly Button _whole, _loved, _show, _folder, _earlier, _later;
    readonly StackPanel _months = new() { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center };
    readonly Border _note;
    Viewer? _viewer;
    Library? _library; FolderWatch? _watch;
    List<MediaItem> _all = [], _shown = [];
    bool _onlyLoved, _scanning, _again, _favDirty; WindowState _before;

    public MainWindow() : this(new UserData(UserData.DefaultDir)) { }

    public MainWindow(UserData user)
    {
        _user = user; _pictures = new Pictures(user.Dir);
        Title = "Album"; Width = 1440; Height = 900; MinWidth = 860; MinHeight = 560;
        Background = Look.Brush(Look.Table); FontFamily = Look.Print; FontSize = 16; Foreground = Look.Brush(Look.TableInk);
        try { Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Album/Assets/album.ico"))); } catch (Exception) { /* bez ikony też działa */ }

        _spread = new SpreadView(user, _pictures, OpenPhoto);
        _spread.Moved += OnMoved;
        _spread.FavoriteChanged += () => _favDirty = true;

        _whole = Make("Cały album", () => ShowLoved(false)); _loved = Make("Ulubione", () => ShowLoved(true));
        _show = Make("Włącz pokaz", StartShow); _folder = Make("Zmień folder", PickFolder);
        _earlier = Make("Wcześniej", () => _spread.GoTo(_spread.Spread - 1)); _later = Make("Później", () => _spread.GoTo(_spread.Spread + 1));
        _show.Classes.Add("glowny");

        var top = new DockPanel { Margin = new Thickness(20, 14, 20, 2), LastChildFill = true };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _whole, _loved } };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _folder, _show } };
        DockPanel.SetDock(left, Dock.Left); DockPanel.SetDock(right, Dock.Right);
        top.Children.Add(left); top.Children.Add(right); top.Children.Add(_status);

        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(20, 0, 20, 14) };
        var months = new Viewbox { Child = _months, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(8, 0) }; Grid.SetColumn(months, 1); Grid.SetColumn(_later, 2);
        bottom.Children.Add(_earlier); bottom.Children.Add(months); bottom.Children.Add(_later);

        _note = new Border { Background = Look.Brush(Look.TableInk), CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 10), IsVisible = false };

        Grid.SetRow(_middle, 1); Grid.SetRow(bottom, 2); Grid.SetRow(_note, 1);
        _root.Children.Add(top); _root.Children.Add(_middle); _root.Children.Add(bottom); _root.Children.Add(_note);
        Content = _root;

        _user.SaveFailed += m => Dispatcher.UIThread.Post(() => Note("Nie udało się zapisać podpisów i ulubionych: " + m));
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Bubble);
        PointerWheelChanged += OnWheel;
        Opened += (_, _) => { if (_user.Folder is { } f) OpenFolder(f); else Message("Tu będzie Twój album.", "Wskaż folder, do którego wrzucasz zdjęcia z iPhone’a. Album ułoży je po kolei, a same pliki zostaną nietknięte.", "Wskaż folder"); };
        Closing += (_, _) => { _user.Flush(); _watch?.Dispose(); _pictures.Dispose(); };
        Refresh();
    }

    public SpreadView Spread => _spread;
    public Viewer? OpenViewer => _viewer;
    public IReadOnlyList<MediaItem> Items => _all;

    static Button Make(string text, Action act) { var b = new Button { Content = text }; b.Click += (_, _) => act(); return b; }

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
        var at = Anchor(); _onlyLoved = only; Rebuild(at);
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
        _spread.SetPages(pages, to < 0 ? was : to);

        if (_all.Count == 0) { if (_library is not null) Message("Ten folder jest jeszcze pusty.", $"{_library.Folder}\nWrzuć tu zdjęcia, a za chwilę same pojawią się na kartkach.", "Wskaż inny folder"); }
        else if (_shown.Count == 0) Message("Nie masz jeszcze ulubionych.", "Kliknij serduszko pod zdjęciem, a trafi na te kartki.", null);
        else Stage(new Viewbox { Child = Detach(_spread), Margin = new Thickness(12, 4) });
        Refresh();
    }

    static Control Detach(Control c) { if (c.Parent is Viewbox v) v.Child = null; return c; }
    void Stage(Control c) { _middle.Children.Clear(); _middle.Children.Add(c); }

    void OnMoved()
    {
        if (Anchor() is { } a) _user.LastSeen = a.Key;
        Refresh();
        KeepFocus();
    }

    /// <summary>Po przewróceniu znika kliknięty miesiąc albo zdjęcie; strzałki mają działać dalej.</summary>
    void KeepFocus() => Dispatcher.UIThread.Post(() =>
    {
        if (_viewer is null && FocusManager?.GetFocusedElement() is not Control { IsEffectivelyVisible: true }) _spread.Focus();
    });

    void Refresh()
    {
        var any = _shown.Count > 0;
        _whole.Classes.Set("tu", !_onlyLoved); _loved.Classes.Set("tu", _onlyLoved);
        _whole.IsVisible = _loved.IsVisible = _show.IsVisible = _all.Count > 0; _folder.IsVisible = _all.Count > 0;
        _show.IsEnabled = any;
        _earlier.IsVisible = _later.IsVisible = any;
        _earlier.IsEnabled = _spread.Spread > 0; _later.IsEnabled = _spread.Spread < _spread.SpreadCount - 1;
        if (_all.Count > 0 || _library is null) _status.Text = any ? Polish.Contents(_shown.Count(i => i.Kind == MediaKind.Photo), _shown.Count(i => i.Kind == MediaKind.Film)) : "";

        _months.Children.Clear();
        if (!any) return;
        var here = _spread.Pages.Count == 0 ? null : _spread.LeftPage ?? _spread.RightPage;
        var year = (_spread.RightPage ?? here)?.Year;
        if (year is not { } y) return;
        var full = _spread.Pages.Where(p => p.Year == y).Select(p => p.Month).ToHashSet();
        for (var m = 1; m <= 12; m++)
        {
            var month = m;
            var b = Make(Polish.Months[m - 1], () => _spread.GoTo(_spread.SpreadOf(y, month)));
            b.Classes.Add("miesiac"); b.IsEnabled = full.Contains(m);
            AutomationProperties.SetName(b, Polish.MonthTitle(y, m));
            if ((_spread.LeftPage is { } l && l.Year == y && l.Month == m) || (_spread.RightPage is { } r && r.Month == m && r.Year == y))
            { b.Classes.Add("tu"); b.Background = Look.Brush(Look.Paper(m)); b.Foreground = Look.Brush(Look.Ink(m)); }
            _months.Children.Add(b);
        }
    }

    // ---------- duże zdjęcie i pokaz ----------

    void OpenPhoto(MediaItem item) => OpenViewerAt(item, false);

    void StartShow() { if (Anchor() is { } a) OpenViewerAt(a, true); }

    void OpenViewerAt(MediaItem item, bool show)
    {
        var list = _shown.ToList(); var at = list.FindIndex(i => i.Key == item.Key);
        if (at < 0) return;
        if (_viewer is not null) CloseViewer();
        _viewer = new Viewer(list, at, show, _user, _pictures);
        Grid.SetRowSpan(_viewer, 3);
        _viewer.Closed += CloseViewer;
        if (show) { _before = WindowState; WindowState = WindowState.FullScreen; }
        _root.Children.Add(_viewer);
    }

    void CloseViewer()
    {
        if (_viewer is not { } v) return;
        _viewer = null; _root.Children.Remove(v);
        if (v.IsShow) WindowState = _before == WindowState.FullScreen ? WindowState.Normal : _before;
        Rebuild(v.Current); KeepFocus(); // podpis lub serduszko mogły się zmienić
    }

    // ---------- komunikaty ----------

    void Message(string title, string text, string? button)
    {
        // Pusta kartka albumu zamiast okienka: to samo miejsce, w którym będą zdjęcia.
        var ink = Look.Ink(1);
        var words = new StackPanel { Spacing = 16, Width = 520, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        words.Children.Add(new TextBlock { Text = title, FontFamily = Look.Hand, FontWeight = FontWeight.Bold, FontSize = 40, Foreground = Look.Brush(ink), TextWrapping = TextWrapping.Wrap });
        if (text.Length > 0) words.Children.Add(new TextBlock { Text = text, FontSize = 18, LineHeight = 26, Foreground = Look.Brush(ink), TextWrapping = TextWrapping.Wrap });
        if (button is not null) { var b = Make(button, PickFolder); b.Classes.Add("papier"); b.Margin = new Thickness(0, 8, 0, 0); words.Children.Add(b); }
        Stage(new EmptyPage { Child = words, Width = 700, Height = 460 });
    }

    sealed class EmptyPage : Decorator
    {
        public override void Render(DrawingContext c)
        {
            var r = new Rect(Bounds.Size);
            c.DrawRectangle(Look.Brush(Look.Cover), null, r.Inflate(10), 6, 6);
            c.FillRectangle(Look.Brush(Look.Paper(1)), r); c.FillRectangle(Look.Grain, r);
            foreach (var (x, y, dx, dy) in new[] { (26d, 26d, 1, 1), (r.Width - 26, 26d, -1, 1), (26d, r.Height - 26, 1, -1), (r.Width - 26, r.Height - 26, -1, -1) })
            {
                var g = new StreamGeometry();
                using (var s = g.Open()) { s.BeginFigure(new Point(x, y), true); s.LineTo(new Point(x + dx * 40, y)); s.LineTo(new Point(x, y + dy * 40)); s.EndFigure(true); }
                c.DrawGeometry(Look.Brush(Look.Corner(1)), null, g);
            }
        }
    }

    int _noteId;
    void Note(string text, string? action = null, Action? act = null)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { new TextBlock { Text = text, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center } } };
        if (action is not null) { var b = Make(action, () => { _note.IsVisible = false; act!(); }); b.Classes.Add("papier"); line.Children.Add(b); }
        _note.Child = line; _note.IsVisible = true;
        var id = ++_noteId;
        DispatcherTimer.RunOnce(() => { if (id == _noteId) _note.IsVisible = false; }, TimeSpan.FromSeconds(12));
    }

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
        _wheelAt = now; _wheel += e.Delta.Y;
        if (Math.Abs(_wheel) < 1) return;
        _spread.GoTo(_spread.Spread + (_wheel < 0 ? 1 : -1)); _wheel = 0;
    }
}
