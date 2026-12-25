namespace Album.Core;

public sealed record Placed(MediaItem Item, double X, double Y, double W, double H, double Tilt);
public sealed record AlbumPage(int Year, int Month, bool Heading, int MonthCount, IReadOnlyList<Placed> Photos);

/// <summary>Rozkłada zdjęcia na kartkach: kolejno według dat, każdy miesiąc od nowej strony.</summary>
public static class Paginator
{
    public const double PageW = 620, PageH = 700;
    public const double CaptionH = 46;
    const double Side = 44, Top = 40, Bottom = 22, HeadingH = 66, Gap = 26;
    static readonly int[] Rhythm = [3, 4, 2, 5, 3, 1, 4, 2];

    public static List<AlbumPage> Build(IReadOnlyList<MediaItem> items)
    {
        var pages = new List<AlbumPage>();
        foreach (var month in items.GroupBy(i => (i.Taken.Year, i.Taken.Month)))
        {
            var all = month.ToList();
            int at = 0, beat = month.Key.Month;
            while (at < all.Count)
            {
                int left = all.Count - at, n = Math.Min(left, Rhythm[beat++ % Rhythm.Length]);
                if (left - n == 1) n = n > 2 ? n - 1 : n + 1; // bez samotnej resztki na ostatniej kartce
                var first = at == 0;
                pages.Add(new AlbumPage(month.Key.Year, month.Key.Month, first, all.Count, Arrange(all.GetRange(at, n), first)));
                at += n;
            }
        }
        return pages;
    }

    static List<Placed> Arrange(List<MediaItem> photos, bool heading)
    {
        double top = Top + (heading ? HeadingH : 0), w = PageW - 2 * Side, h = PageH - top - Bottom;
        List<int[]> best = []; double bestScore = -1;
        foreach (var split in Splits(photos.Count))
        {
            var (rows, scale) = Fit(photos, split, w, h);
            double area = 0, smallest = double.MaxValue;
            foreach (var r in rows) foreach (var i in r.Items) { var a = r.H * scale * r.H * scale * i.Aspect; area += a; smallest = Math.Min(smallest, a); }
            var score = area + smallest * photos.Count * 0.6;
            if (score > bestScore) { bestScore = score; best = [split]; }
        }

        var (lines, s) = Fit(photos, best[0], w, h);
        var used = lines.Sum(r => r.H * s + CaptionH) + Gap * 0.5 * (lines.Count - 1);
        var y = top + Math.Max(0, (h - used) * 0.38);
        var result = new List<Placed>();
        var toLeft = (photos[0].Size & 1) == 0;
        foreach (var r in lines)
        {
            var rowW = r.Items.Sum(i => i.Aspect * r.H * s) + Gap * (r.Items.Count - 1);
            var slack = w - rowW;
            // Wąskie rzędy przyklejone raz bliżej jednego, raz drugiego brzegu, jak ręką, nie od linijki.
            var x = Side + slack * (r.Items.Count == 1 && lines.Count == 1 ? 0.5 : toLeft ? 0.16 : 0.84);
            toLeft = !toLeft;
            foreach (var i in r.Items)
            {
                var pw = i.Aspect * r.H * s;
                result.Add(new Placed(i, x, y, pw, r.H * s, Tilt(i)));
                x += pw + Gap;
            }
            y += r.H * s + CaptionH + Gap * 0.5;
        }
        return result;
    }

    sealed record Row(List<MediaItem> Items, double H);

    static (List<Row>, double) Fit(List<MediaItem> photos, int[] split, double w, double h)
    {
        var rows = new List<Row>(); var at = 0;
        foreach (var n in split)
        {
            var items = photos.GetRange(at, n); at += n;
            rows.Add(new Row(items, (w - Gap * (n - 1)) / items.Sum(i => i.Aspect)));
        }
        var room = h - rows.Count * CaptionH - Gap * 0.5 * (rows.Count - 1);
        return (rows, Math.Min(1, room / rows.Sum(r => r.H)));
    }

    static IEnumerable<int[]> Splits(int n)
    {
        for (var mask = 0; mask < 1 << (n - 1); mask++)
        {
            var parts = new List<int>(); var run = 1;
            for (var b = 0; b < n - 1; b++) { if ((mask >> b & 1) == 1) { parts.Add(run); run = 1; } else run++; }
            parts.Add(run);
            if (parts.Count <= 3 && parts.Max() <= 3) yield return parts.ToArray();
        }
    }

    static double Tilt(MediaItem i)
    {
        uint h = 2166136261;
        foreach (var c in i.Key) h = (h ^ c) * 16777619;
        return (h % 1000 / 1000.0 - 0.5) * 2.4;
    }
}
