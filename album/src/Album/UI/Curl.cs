using Album.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace Album.UI;

/// <summary>Kartka w powietrzu. P: 0 leży po prawej, 1 leży po lewej. Slant: o ile róg wyprzedza resztę.</summary>
public sealed class Sheet
{
    public SKImage? Front, Back;
    public double P, Slant;
}

/// <summary>Rysuje wyginające się kartki: siatka punktów na prawdziwym łuku, z perspektywą i światłem.</summary>
public sealed class Curl : Control
{
    const int Cols = 22, Rows = 5;
    readonly List<Sheet> _sheets;
    /// <summary>Strony leżące pod spodem jako gotowe obrazy: nie trzeba ich rysować od nowa w każdej klatce.</summary>
    public SKImage? Left, Right;
    public Curl(List<Sheet> sheets) { _sheets = sheets; IsHitTestVisible = false; Width = 2 * Paginator.PageW; Height = Paginator.PageH; ClipToBounds = false; }

    /// <summary>Zdjęcie gotowej kartki w rozdzielczości ekranu.</summary>
    public static SKImage? Snap(Control page, double scale)
    {
        var px = new PixelSize((int)Math.Ceiling(Paginator.PageW * scale), (int)Math.Ceiling(Paginator.PageH * scale));
        using var rt = new RenderTargetBitmap(px, new Vector(96 * scale, 96 * scale));
        rt.Render(page);
        var info = new SKImageInfo(px.Width, px.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var bmp = new SKBitmap(info);
        rt.CopyPixels(new PixelRect(px), bmp.GetPixels(), bmp.ByteCount, bmp.RowBytes);
        bmp.SetImmutable();
        return SKImage.FromBitmap(bmp);
    }

    public override void Render(DrawingContext c)
    {
        // Dalsze kartki po prawej leżą niżej, po lewej odwrotnie.
        var order = _sheets.Select((s, i) => (s, i)).ToList();
        var right = order.Where(x => x.s.P < .5).OrderByDescending(x => x.i); var left = order.Where(x => x.s.P >= .5).OrderBy(x => x.i);
        var paper = Look.Page; var meshes = right.Concat(left).Select(x => new Mesh(x.s, new SKColor(paper.R, paper.G, paper.B))).ToArray();
        c.Custom(new Draw(new Rect(-300, -300, Width + 600, Height + 600), meshes, Look.Dark, Left, Right));
    }

    /// <summary>Punkty jednej kartki, policzone raz na klatkę.</summary>
    sealed class Mesh
    {
        public readonly SKPoint[] At = new SKPoint[(Cols + 1) * (Rows + 1)];
        public readonly float[] Light = new float[(Cols + 1) * (Rows + 1)];
        public readonly SKImage? Front, Back; public readonly SKColor Paper; public readonly float Lift, Edge;

        public Mesh(Sheet sheet, SKColor paper)
        {
            Front = sheet.Front; Back = sheet.Back; Paper = paper;
            const double lag = .42, eye = 2300; double w = Paginator.PageW, h = Paginator.PageH, ds = w / Cols;
            for (var r = 0; r <= Rows; r++)
            {
                var v = (double)r / Rows; var p = Math.Clamp(sheet.P + sheet.Slant * (v - .5) * Math.Sin(Math.PI * Math.Clamp(sheet.P, 0, 1)), 0, 1);
                double x = 0, z = 0;
                for (var k = 0; k <= Cols; k++)
                {
                    // Brzeg wyprzedza grzbiet, więc papier się wygina.
                    var t = Math.Clamp(p * (1 + lag) - lag * (1 - (double)k / Cols), 0, 1); var a = Math.PI * (t * t * (3 - 2 * t) * .35 + t * .65);
                    if (k > 0) { x += Math.Cos(a) * ds; z += Math.Sin(a) * ds; }
                    var near = eye / (eye - z * .4); var i = r * (Cols + 1) + k;
                    At[i] = new SKPoint((float)(w + x * near), (float)(h * .5 + (v - .5) * h * near));
                    var facing = Math.Cos(a); // 1 przód do nas, 0 bokiem, -1 tył do nas
                    Light[i] = (float)(1 - .34 * Math.Pow(1 - Math.Abs(facing), 1.3) + (facing < 0 ? .0 : 0));
                }
                if (r == Rows / 2) { Edge = At[r * (Cols + 1) + Cols].X; }
            }
            Lift = (float)Math.Sin(Math.PI * Math.Clamp(sheet.P, 0, 1));
        }
    }

    sealed class Draw(Rect bounds, Mesh[] meshes, bool dark, SKImage? left, SKImage? right) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point p) => false;
        public bool Equals(ICustomDrawOperation? other) => false;
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } f) return;
            using var lease = f.Lease(); var c = lease.SkCanvas;
            using var flat = new SKPaint { FilterQuality = SKFilterQuality.Low }; float w = (float)Paginator.PageW, h = (float)Paginator.PageH;
            if (left is not null) c.DrawImage(left, new SKRect(0, 0, w, h), flat);
            if (right is not null) c.DrawImage(right, new SKRect(w, 0, 2 * w, h), flat);
            foreach (var m in meshes) Shadow(c, m);
            foreach (var m in meshes) { Side(c, m, true); Side(c, m, false); }
        }

        void Shadow(SKCanvas c, Mesh m)
        {
            // Cień kartki pada na tę stronę, nad którą właśnie wisi.
            float w = (float)Paginator.PageW, h = (float)Paginator.PageH; var reach = m.Edge - w; if (Math.Abs(reach) < 2) return;
            var far = w + Math.Clamp(reach * 1.18f + Math.Sign(reach) * 46 * m.Lift, -w, w);
            var a = (byte)((dark ? 120 : 62) * m.Lift);
            using var paint = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(w, 0), new SKPoint(far, 0), [new SKColor(8, 14, 26, a), new SKColor(8, 14, 26, (byte)(a * .8)), new SKColor(8, 14, 26, 0)], [0, .72f, 1], SKShaderTileMode.Clamp) };
            c.DrawRect(SKRect.Create(Math.Min(w, far), 0, Math.Abs(far - w), h), paint);
        }

        static void Side(SKCanvas c, Mesh m, bool front)
        {
            var img = front ? m.Front : m.Back; float iw = img?.Width ?? 1, ih = img?.Height ?? 1;
            var at = new List<SKPoint>(); var tex = new List<SKPoint>(); var col = new List<SKColor>();
            for (var k = 0; k < Cols; k++)
                for (var r = 0; r < Rows; r++)
                {
                    int a = r * (Cols + 1) + k, b = a + 1, d = a + Cols + 1, e = d + 1;
                    Tri(a, b, d); Tri(b, e, d);
                }
            void Tri(int a, int b, int d)
            {
                SKPoint A = m.At[a], B = m.At[b], D = m.At[d];
                if ((B.X - A.X) * (D.Y - A.Y) - (B.Y - A.Y) * (D.X - A.X) > 0 != front) return;
                P(a); P(b); P(d);
            }
            void P(int i)
            {
                at.Add(m.At[i]); var u = (float)(i % (Cols + 1)) / Cols; var v = (float)(i / (Cols + 1)) / Rows;
                tex.Add(new SKPoint((front ? u : 1 - u) * iw, v * ih));
                var l = m.Light[i]; col.Add(img is null ? new SKColor((byte)(m.Paper.Red * l), (byte)(m.Paper.Green * l), (byte)(m.Paper.Blue * l)) : new SKColor((byte)(255 * l), (byte)(255 * l), (byte)(255 * l)));
            }
            if (at.Count == 0) return;
            using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.Low };
            if (img is not null) paint.Shader = img.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp);
            else paint.Color = SKColors.White;
            using var verts = SKVertices.CreateCopy(SKVertexMode.Triangles, at.ToArray(), tex.ToArray(), col.ToArray());
            c.DrawVertices(verts, img is null ? SKBlendMode.Dst : SKBlendMode.Modulate, paint);
        }
    }
}
