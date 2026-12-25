using Album.Core;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Album.UI;

/// <summary>Materiał albumu: dwanaście kartonów na dwanaście miesięcy, obrus pod spodem i okładka.</summary>
public static class Look
{
    public static readonly Color Table = Color.Parse("#BFCBCF"), TableInk = Color.Parse("#1F2E35"), Cover = Color.Parse("#4A1F2B");

    // Zima granatowa, wiosna zielona, lato słoneczne, jesień ruda: kolor kartki mówi, jaka to pora roku.
    static readonly Color[] Papers = new[] { "#2F4A66", "#475A80", "#5C7A6A", "#3F7F58", "#2C7350", "#DDB13A", "#EBA92C", "#DD8736", "#A84B2C", "#87343A", "#573F55", "#22473F" }.Select(Color.Parse).ToArray();

    public static Color Paper(int month) => Papers[month - 1];
    public static Color Ink(int month) => month is >= 6 and <= 8 ? Color.Parse("#33200F") : Color.Parse("#FBFAF3");
    public static IBrush Brush(Color c) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(c);
    public static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static Color Corner(int month) => Mix(Paper(month), Colors.Black, 0.34);

    public static readonly FontFamily Hand = new("avares://Album/Assets#Kalam");
    public static readonly FontFamily Print = new("avares://Album/Assets#Familjen Grotesk");

    static ImageBrush? _grain;
    /// <summary>Włókna w kartonie: krótkie, rzadkie, jaśniejsze i ciemniejsze od papieru.</summary>
    public static ImageBrush Grain => _grain ??= MakeGrain();

    static unsafe ImageBrush MakeGrain()
    {
        const int n = 256;
        var bmp = new WriteableBitmap(new PixelSize(n, n), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        var r = new Random(7);
        using (var fb = bmp.Lock())
        {
            new Span<byte>((void*)fb.Address, fb.RowBytes * n).Clear();
            void Dot(int x, int y, bool light, byte a)
            {
                var p = (byte*)fb.Address + (y & n - 1) * fb.RowBytes + (x & n - 1) * 4;
                var v = light ? a : (byte)0;
                p[0] = p[1] = p[2] = v; p[3] = a;
            }
            for (var i = 0; i < 9000; i++) Dot(r.Next(n), r.Next(n), r.Next(2) == 0, (byte)r.Next(4, 15));
            for (var i = 0; i < 90; i++)
            {
                double x = r.Next(n), y = r.Next(n), d = r.NextDouble() * 6.3; var light = r.Next(3) > 0; var a = (byte)r.Next(9, 21);
                for (var k = r.Next(5, 17); k > 0; k--) { Dot((int)x, (int)y, light, a); d += r.NextDouble() * 0.5 - 0.25; x += Math.Cos(d); y += Math.Sin(d); }
            }
        }
        return new ImageBrush(bmp) { TileMode = TileMode.Tile, Stretch = Stretch.None, DestinationRect = new RelativeRect(0, 0, n, n, RelativeUnit.Absolute) };
    }

    public static readonly Geometry Heart = Geometry.Parse("M 12,21 C 5,15.5 2,12 2,8 A 5.2,5.2 0 0 1 12,6 A 5.2,5.2 0 0 1 22,8 C 22,12 19,15.5 12,21 Z");
}
