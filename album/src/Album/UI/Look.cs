using Album.Core;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Album.UI;

/// <summary>Kolory i pismo. Kartki są spokojne, bo kolor mają wnosić zdjęcia.</summary>
public static class Look
{
    public static bool Dark { get; set; }
    static Color Pick(string light, string dark) => Color.Parse(Dark ? dark : light);
    public static Color Desk => Pick("#E9EDF2", "#1B1D21");
    public static Color Page => Pick("#FDFDFE", "#2A2D33");
    public static Color Text => Pick("#1A1D21", "#F3F4F6");
    public static Color Soft => Pick("#5D6673", "#A9B0BB");
    public static Color Line => Pick("#D5DAE1", "#3C4048");

    // Miesiąc ma swój odcień: chłodny zimą, zielony wiosną, ciepły latem, rudy jesienią.
    static readonly double[] Hues = [214, 232, 168, 146, 128, 44, 34, 22, 12, 354, 312, 196];
    public static Color Accent(int month) => new HslColor(1, Hues[month - 1], Dark ? .62 : .58, month is 6 or 7 ? (Dark ? .62 : .40) : Dark ? .68 : .42).ToRgb();

    public static IBrush Brush(Color c) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(c);
    public static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    public static readonly FontFamily Hand = new("avares://Album/Assets#Kalam");
    /// <summary>Pismo Windows 11, a gdy go nie ma, własny krój.</summary>
    public static readonly FontFamily Print = Find("Segoe UI Variable Text") ?? Find("Segoe UI") ?? new FontFamily("avares://Album/Assets#Familjen Grotesk");
    static FontFamily? Find(string name) => FontManager.Current.SystemFonts.Any(f => f.Name == name) ? new FontFamily(name) : null;
}
