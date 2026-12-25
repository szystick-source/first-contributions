using Album.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Album.UI;

/// <summary>Światło za albumem: rozmyte kolory zdjęć, które właśnie leżą na kartkach, w tych samych miejscach.</summary>
public sealed class Glow : Control
{
    RenderTargetBitmap? _now, _was; double _t = 1; Anim? _a;
    /// <summary>Własne tło i siła, gdy światło ma być inne niż za albumem (np. za powiększonym zdjęciem).</summary>
    public Color? Base { get; init; }
    public double? Strength { get; init; }
    public Glow() { IsHitTestVisible = false; RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.LowQuality); }

    public void Take(IEnumerable<(Bitmap Pic, Rect Where)> pics)
    {
        // Malutki obrazek rozciągnięty na całe okno daje rozmycie za darmo.
        var list = pics.ToList(); if (list.Count == 0) return;
        var b = new RenderTargetBitmap(new PixelSize(9, 6));
        using (var c = b.CreateDrawingContext())
        {
            c.FillRectangle(Look.Brush(Base ?? Look.Desk), new Rect(0, 0, 9, 6));
            foreach (var (pic, r) in list)
                using (c.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.MediumQuality }))
                    c.DrawImage(pic, new Rect(pic.Size), new Rect(r.X * 9, r.Y * 6, r.Width * 9, r.Height * 6).Inflate(.7));
        }
        // Rozciągnięcie w dwóch krokach, żeby między plamami nie było widać granic.
        var soft = new RenderTargetBitmap(new PixelSize(72, 48));
        using (var c = soft.CreateDrawingContext()) using (c.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
        {
            c.DrawImage(b, new Rect(b.Size), new Rect(-8, -8, 88, 64));
            foreach (var (dx, dy) in new[] { (5, 0), (-5, 0), (0, 5), (0, -5), (4, 4), (-4, -4), (4, -4), (-4, 4) }) using (c.PushOpacity(.22)) c.DrawImage(b, new Rect(b.Size), new Rect(-8 + dx, -8 + dy, 88, 64));
        }
        _was = _now; _now = soft; _a?.Stop(); _t = 0;
        _a = Anim.Run(this, 900, t => { _t = t; InvalidateVisual(); }, () => _was = null, Anim.InOut);
    }

    public override void Render(DrawingContext c)
    {
        var all = new Rect(Bounds.Size); var strong = Strength ?? (Look.Dark ? .34 : .42);
        if (Base is { } dark) c.FillRectangle(Look.Brush(dark), all);
        if (_was is not null) using (c.PushOpacity(strong * (1 - _t))) c.DrawImage(_was, new Rect(_was.Size), all);
        if (_now is not null) using (c.PushOpacity(strong * _t)) c.DrawImage(_now, new Rect(_now.Size), all);
    }
}
