using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Album.UI;

/// <summary>Jedna kartka albumu.</summary>
public sealed class PageView : Canvas
{
    readonly AlbumPage? _page; readonly bool _left;
    public Color Paper { get; }

    public PageView(AlbumPage? page, bool left, UserData user, Pictures pictures, Action<MediaItem> open, Action favoriteChanged)
    {
        _page = page; _left = left;
        Width = Paginator.PageW; Height = Paginator.PageH; ClipToBounds = true;
        Paper = page is null ? Look.Mix(Look.Cover, Colors.White, 0.12) : Look.Paper(page.Month);
        Children.Add(new Painted(Draw) { Width = Width, Height = Height });
        if (page is null) return;
        if (page.Heading)
        {
            var title = new TextBlock { Text = Polish.MonthTitle(page.Year, page.Month), FontFamily = Look.Hand, FontWeight = FontWeight.Bold, FontSize = 44, Foreground = Look.Brush(Look.Ink(page.Month)), RenderTransform = new RotateTransform(-1.2) };
            SetLeft(title, 42); SetTop(title, 14);
            Children.Add(title);
        }
        foreach (var p in page.Photos) Children.Add(new PhotoCard(p, page.Month, user, pictures, open, favoriteChanged));
    }

    void Draw(DrawingContext c)
    {
        var r = new Rect(0, 0, Width, Height);
        c.FillRectangle(Look.Brush(Paper), r);
        c.FillRectangle(Look.Grain, r);
        // Kartka wygina się przy grzbiecie, więc tam gaśnie światło.
        var fold = new LinearGradientBrush { StartPoint = new RelativePoint(_left ? 1 : 0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(_left ? 0 : 1, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromArgb(105, 0, 0, 0), 0), new GradientStop(Color.FromArgb(28, 0, 0, 0), 0.28), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) } };
        c.FillRectangle(fold, _left ? new Rect(Width - 60, 0, 60, Height) : new Rect(0, 0, 60, Height));
    }
}

/// <summary>Tło rysowane ręcznie, dokładane jako pierwsze dziecko.</summary>
public sealed class Painted(Action<DrawingContext> draw) : Control
{
    public override void Render(DrawingContext c) => draw(c);
}
