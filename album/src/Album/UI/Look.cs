using Album.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Album.UI;

/// <summary>Kolory i pismo. Neutralne odcienie Windows 11, bo kolor mają wnosić zdjęcia.</summary>
public static class Look
{
    public static bool Dark { get; set; }
    static Color Pick(string light, string dark) => Color.Parse(Dark ? dark : light);
    public static Color Desk => Pick("#F3F3F3", "#202020");
    public static Color Page => Pick("#FBFBFB", "#2B2B2B");
    public static Color Text => Pick("#1B1B1B", "#FFFFFF");
    public static Color Soft => Pick("#5D5D5D", "#C5C5C5");
    public static Color Line => Pick("#E2E2E2", "#3A3A3A");

    public static IBrush Brush(Color c) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(c);

    /// <summary>Kolor wiodący ustawiony przez użytkownika w Windows.</summary>
    public static IBrush Accent(Avalonia.Controls.Control c) => c.TryFindResource("SystemControlHighlightAccentBrush", c.ActualThemeVariant, out var b) && b is IBrush brush ? brush : Brush(Color.Parse("#0067C0"));

    /// <summary>Pismo Windows 11, a gdy go nie ma, własny krój.</summary>
    public static readonly FontFamily Print = Find("Segoe UI Variable Text") ?? Find("Segoe UI") ?? new FontFamily("avares://Album/Assets#Familjen Grotesk");
    static FontFamily? Find(string name) => FontManager.Current.SystemFonts.Any(f => f.Name == name) ? new FontFamily(name) : null;
}
