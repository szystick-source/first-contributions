using Album.Core;
using Album.Media;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Album.UI;

/// <summary>Podgląd kartek nad osią czasu: widać, co tam jest, zanim się tam pójdzie.</summary>
public sealed class Preview : Control
{
    const double K = .27, Pad = 10, Foot = 30; static readonly double W = Paginator.PageW * 2 * K + Pad * 2, H = Paginator.PageH * K + Pad + Foot;
    readonly Pictures _pictures; IReadOnlyList<AlbumPage> _pages = []; string _title = ""; double _x, _to; int _at = -1, _turn; Anim? _a; bool _sliding, _on;
    readonly TranslateTransform _move = new();

    public Preview(Pictures pictures) { _pictures = pictures; Width = W; Height = H; HorizontalAlignment = HorizontalAlignment.Left; VerticalAlignment = VerticalAlignment.Bottom; IsHitTestVisible = false; Opacity = 0; IsVisible = false; RenderTransform = _move; ZIndex = 5; }

    public void Show(int spread, double x, double room, IReadOnlyList<AlbumPage> pages, string title)
    {
        if (spread < 0) { if (!_on) return; _on = false; _turn++; Fade(0); return; }
        _to = Math.Clamp(x - W / 2, 12, Math.Max(12, room - W - 12)); if (!_on) _x = _to;
        if (_on && spread == _at) return;
        var hidden = !_on; _on = true; _at = spread; _pages = pages; _title = title; if (hidden) Fade(1); Slide(); InvalidateVisual(); Fetch(++_turn);
    }

    IEnumerable<(AlbumPage Page, double X)> Both() { if (_at < 0) yield break; if (_at * 2 < _pages.Count) yield return (_pages[_at * 2], 0); if (_at * 2 + 1 < _pages.Count) yield return (_pages[_at * 2 + 1], Paginator.PageW); }

    /// <summary>Ostre miniatury dopiero, gdy kursor się zatrzyma. Wcześniej wystarczą plamy kolorów.</summary>
    async void Fetch(int turn)
    {
        await Task.Delay(110); if (turn != _turn) return;
        foreach (var p in Both().SelectMany(b => b.Page.Photos).Where(p => !p.Item.Broken).ToList()) { await _pictures.Get(p.Item); if (turn != _turn) return; InvalidateVisual(); }
    }

    void Fade(double to)
    {
        double a = Opacity; IsVisible = true; _a?.Stop();
        _a = Anim.Run(this, to > 0 ? 200 : 140, t => { Opacity = a + (to - a) * t; _move.Y = 12 * (1 - Opacity); }, () => { if (to == 0) IsVisible = false; });
    }

    void Slide()
    {
        _move.X = _x; if (_sliding || TopLevel.GetTopLevel(this) is not { } top) return; _sliding = true;
        void Tick(TimeSpan _) { _x += (_to - _x) * (Motion.Allowed ? .3 : 1); _move.X = _x; if (Math.Abs(_to - _x) < .4) { _move.X = _x = _to; _sliding = false; } else top.RequestAnimationFrame(Tick); }
        top.RequestAnimationFrame(Tick);
    }

    public override void Render(DrawingContext c)
    {
        var all = new Rect(Bounds.Size);
        c.DrawRectangle(Look.Brush(Look.Dark ? Color.Parse("#33373E") : Color.Parse("#F7F9FB")), new Pen(Look.Brush(Look.Line)), new RoundedRect(all, 10), new BoxShadows(new BoxShadow { OffsetY = 10, Blur = 30, Color = Color.FromArgb(90, 10, 16, 28) }));
        using (c.PushTransform(Matrix.CreateScale(K, K) * Matrix.CreateTranslation(Pad, Pad)))
        {
            c.DrawRectangle(Look.Brush(Look.Page), null, new RoundedRect(new Rect(0, 0, Paginator.PageW * 2, Paginator.PageH), 14));
            foreach (var (page, x) in Both())
                foreach (var p in page.Photos)
                {
                    var r = new Rect(x + p.X, p.Y, p.W, p.H); var shape = new RoundedRect(r, 12);
                    var sharp = _pictures.Ready(p.Item); var pic = sharp ?? _pictures.Tones.Blur(p.Item);
                    if (pic is null) { c.DrawRectangle(Look.Brush(Look.Line), null, shape); continue; }
                    using (c.PushClip(shape)) using (c.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.MediumQuality }))
                        c.DrawImage(pic, sharp is null ? new Rect(.5, .5, Tones.N - 1, Tones.N - 1) : new Rect(pic.Size), r);
                }
            c.FillRectangle(Look.Brush(Color.FromArgb(40, 20, 28, 40)), new Rect(Paginator.PageW - 2, 0, 4, Paginator.PageH));
        }
        var t = new FormattedText(_title, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Print, weight: FontWeight.SemiBold), 13.5, Look.Brush(Look.Text));
        c.DrawText(t, new Point((all.Width - t.Width) / 2, all.Height - Foot + (Foot - t.Height) / 2));
    }
}
