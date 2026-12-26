using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Album.UI;

/// <summary>„Podobne chwile”: zdjęcia z innych dni o podobnych kolorach i układzie. Ten sam zachód słońca trzy lata wcześniej.</summary>
public sealed class SimilarPane : Border
{
    public const double Wide = 316; const int Most = 12;
    readonly IReadOnlyList<MediaItem> _items; readonly Pictures _pictures; readonly WrapPanel _grid = new() { ItemWidth = 142, Margin = new Thickness(12, 0, 0, 12) }; int _turn;
    readonly TextBlock _none = new() { Text = "Kolory zdjęć jeszcze się liczą albo nie ma nic podobnego z innych dni.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0), Foreground = Look.Brush(Color.Parse("#C5C5C5")), IsVisible = false };
    public event Action<int>? Chosen;
    public TranslateTransform Shift { get; } = new() { X = Wide + 20 };

    public SimilarPane(IReadOnlyList<MediaItem> items, Pictures pictures)
    {
        _items = items; _pictures = pictures; Width = Wide; HorizontalAlignment = HorizontalAlignment.Right; Margin = new Thickness(0, 52, 12, 12); CornerRadius = new CornerRadius(8); ClipToBounds = true;
        Background = Look.Brush(Color.FromArgb(235, 32, 32, 32)); BorderBrush = Look.Brush(Color.FromArgb(24, 255, 255, 255)); BorderThickness = new Thickness(1); RenderTransform = Shift; IsVisible = false;
        var head = new TextBlock { Text = "Podobne chwile", FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(16, 14, 16, 12) }; DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(_none, Dock.Top);
        Child = new DockPanel { Children = { head, _none, new ScrollViewer { Content = _grid } } };
    }

    /// <summary>Od najbardziej podobnych. Z jednego dnia najwyżej dwa, żeby seria ujęć nie zajęła całej listy.</summary>
    public static List<int> Find(IReadOnlyList<MediaItem> items, int at, Tones tones)
    {
        if (tones.Of(items[at]) is not { } mine) return [];
        var days = new Dictionary<DateTime, int>(); var found = new List<int>();
        foreach (var (i, far) in Enumerable.Range(0, items.Count).Where(i => Math.Abs((items[i].Taken - items[at].Taken).TotalHours) > 20 && !items[i].Broken)
            .Select(i => (i, tones.Of(items[i]) is { } t ? Tones.Far(mine, t) : double.MaxValue)).Where(x => x.Item2 < 62).OrderBy(x => x.Item2))
        {
            var day = items[i].Taken.Date; var n = days.GetValueOrDefault(day); if (n >= 2) continue;
            days[day] = n + 1; found.Add(i); if (found.Count == Most) break;
        }
        return found;
    }

    public async void Show(int at)
    {
        var turn = ++_turn; var found = await Task.Run(() => Find(_items, at, _pictures.Tones)); if (turn != _turn) return;
        _grid.Children.Clear(); _none.IsVisible = found.Count == 0; var n = 0;
        foreach (var i in found) { var t = new Tile(_items[i], _pictures); t.Pressed += () => Chosen?.Invoke(i); _grid.Children.Add(t); t.Opacity = 0; Anim.Run(t, 320, k => { t.Opacity = k; t.RenderTransform = new TranslateTransform { Y = 14 * (1 - k) }; }, null, Anim.Slow, 30 * n++); }
    }

    sealed class Tile : Control
    {
        readonly MediaItem _item; readonly Pictures _pictures; double _lift; Anim? _a; public event Action? Pressed;
        public Tile(MediaItem item, Pictures pictures)
        {
            _item = item; _pictures = pictures; Width = 136; Height = 132; Margin = new Thickness(0, 0, 6, 8); HorizontalAlignment = HorizontalAlignment.Left; Focusable = true; AutomationProperties.SetName(this, "Przejdź do zdjęcia z " + Polish.Day(item.Taken));
            RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.MediumQuality);
            if (pictures.Ready(item) is null) Fetch();
        }
        async void Fetch() { if (await _pictures.Rough(_item) is not null) InvalidateVisual(); await _pictures.Get(_item); InvalidateVisual(); }
        void Lift(double to) { var from = _lift; _a?.Stop(); _a = Anim.Run(this, 200, t => { _lift = from + (to - from) * t; InvalidateVisual(); }); }
        protected override void OnPointerEntered(PointerEventArgs e) => Lift(1);
        protected override void OnPointerExited(PointerEventArgs e) => Lift(0);
        protected override void OnPointerPressed(PointerPressedEventArgs e) => e.Handled = true;
        protected override void OnPointerReleased(PointerReleasedEventArgs e) { e.Handled = true; if (new Rect(Bounds.Size).Contains(e.GetPosition(this))) Pressed?.Invoke(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Pressed?.Invoke(); } }
        protected override AutomationPeer OnCreateAutomationPeer() => new PressPeer(this, () => Pressed?.Invoke());
        public override void Render(DrawingContext c)
        {
            c.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); var r = new Rect(0, 0, 136, 104); var pic = _pictures.Any(_item);
            if (pic is not null) using (c.PushClip(new RoundedRect(r, 6)))
            {
                var k = Math.Max(r.Width / pic.Size.Width, r.Height / pic.Size.Height) * (1 + .06 * _lift); double w = r.Width / k, h = r.Height / k;
                c.DrawImage(pic, new Rect((pic.Size.Width - w) / 2, (pic.Size.Height - h) / 2, w, h), r);
            }
            if (_lift > .01 || IsFocused) c.DrawRectangle(null, new Pen(Look.Brush(Color.FromArgb((byte)(255 * Math.Max(_lift, IsFocused ? 1 : 0)), 255, 255, 255)), 2), new RoundedRect(r.Deflate(1), 5));
            var t = new FormattedText(Polish.Day(_item.Taken), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Print), 12, Look.Brush(Color.Parse("#D0D0D0")));
            c.DrawText(t, new Point(1, 109));
        }
    }
}
