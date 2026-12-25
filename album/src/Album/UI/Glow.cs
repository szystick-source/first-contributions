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
    public Glow() { IsHitTestVisible = false; RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality); }

    public void Take(IEnumerable<(Bitmap Pic, Rect Where)> pics)
    {
        // Malutki obrazek rozciągnięty na całe okno daje rozmycie za darmo.
        var list = pics.ToList(); if (list.Count == 0) return;
        var b = new RenderTargetBitmap(new PixelSize(14, 9));
        using (var c = b.CreateDrawingContext())
        {
            c.FillRectangle(Look.Brush(Look.Desk), new Rect(0, 0, 14, 9));
            foreach (var (pic, r) in list)
                using (c.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.MediumQuality }))
                    c.DrawImage(pic, new Rect(pic.Size), new Rect(r.X * 14, r.Y * 9, r.Width * 14, r.Height * 9).Inflate(.8));
        }
        _was = _now; _now = b; _a?.Stop(); _t = 0;
        _a = Anim.Run(this, 900, t => { _t = t; InvalidateVisual(); }, () => _was = null, Anim.InOut);
    }

    public override void Render(DrawingContext c)
    {
        var all = new Rect(Bounds.Size); var strong = Look.Dark ? .34 : .42;
        if (_was is not null) using (c.PushOpacity(strong * (1 - _t))) c.DrawImage(_was, new Rect(_was.Size), all);
        if (_now is not null) using (c.PushOpacity(strong * _t)) c.DrawImage(_now, new Rect(_now.Size), all);
    }
}
