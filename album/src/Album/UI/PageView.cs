using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Album.UI;

/// <summary>Jedna kartka albumu.</summary>
public sealed class PageView : Canvas
{
    readonly bool _left;

    public PageView(AlbumPage? page, bool left, UserData user, Pictures pictures, Action<MediaItem> open, Action favoriteChanged)
    {
        _left = left;
        Width = Paginator.PageW; Height = Paginator.PageH;
        Children.Add(new Painted(Draw) { Width = Width, Height = Height });
        if (page is null) return;
        if (page.Heading)
        {
            var name = Polish.MonthTitle(page.Year, page.Month);
            var title = new TextBlock { FontFamily = Look.Print, FontSize = 32, Inlines = [
                new Run(name[..^5]) { Foreground = Look.Brush(Look.Accent(page.Month)), FontWeight = FontWeight.SemiBold }, new Run("  " + page.Year) { Foreground = Look.Brush(Look.Soft) }] };
            SetLeft(title, 40); SetTop(title, 26);
            Children.Add(title);
        }
        foreach (var p in page.Photos) Children.Add(new PhotoCard(p, user, pictures, open, favoriteChanged));
    }

    public IEnumerable<PhotoCard> Cards => Children.OfType<PhotoCard>();

    void Draw(DrawingContext c)
    {
        var r = new Rect(0, 0, Width, Height);
        c.DrawRectangle(Look.Brush(Look.Page), null, new RoundedRect(r, _left ? 10 : 0, _left ? 0 : 10, _left ? 0 : 10, _left ? 10 : 0));
        // Kartka wygina się przy grzbiecie, więc tam gaśnie światło, a tuż obok łapie blask.
        byte deep = (byte)(Look.Dark ? 95 : 46), mid = (byte)(Look.Dark ? 30 : 13);
        var fold = new LinearGradientBrush { StartPoint = new RelativePoint(_left ? 1 : 0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(_left ? 0 : 1, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromArgb(deep, 12, 20, 34), 0), new GradientStop(Color.FromArgb(mid, 12, 20, 34), 0.22), new GradientStop(Color.FromArgb((byte)(mid / 3), 12, 20, 34), 0.55), new GradientStop(Color.FromArgb(0, 12, 20, 34), 1) } };
        c.FillRectangle(fold, _left ? new Rect(Width - 110, 0, 110, Height) : new Rect(0, 0, 110, Height));
    }
}

/// <summary>Tło rysowane ręcznie, dokładane jako pierwsze dziecko.</summary>
public sealed class Painted(Action<DrawingContext> draw) : Control
{
    public override void Render(DrawingContext c) => draw(c);
}
