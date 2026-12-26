namespace Album.Core;

public sealed record Placed(MediaItem Item, double X, double Y, double W, double H);
public sealed record AlbumPage(int Year, int Month, double W, double H, IReadOnlyList<Placed> Photos);

/// <summary>Układa zdjęcia w strony wielkości okna: kolejno według dat, każdy miesiąc od nowej strony.</summary>
public static class Paginator
{
    public const double Gap = 8;
    const int Most = 10;
    /// <summary>Najwyżej tyle razy kadr może być węższy lub szerszy od zdjęcia. Całe widać po kliknięciu.</summary>
    public const double Crop = 1.22;

    public static List<AlbumPage> Build(IReadOnlyList<MediaItem> items, double w = 1120, double h = 660, bool months = true)
    {
        w = Math.Max(300, w); h = Math.Max(240, h);
        // Na większym oknie mieści się więcej zdjęć, a nie tylko większe.
        var room = Math.Clamp((int)Math.Round(w * h / 92000), 3, Most);
        var pages = new List<AlbumPage>();
        foreach (var month in items.GroupBy(i => months ? (i.Taken.Year, i.Taken.Month) : (0, 0)))
        {
            var all = month.ToList(); int many = (all.Count + room - 1) / room, at = 0;
            for (var p = 0; p < many; p++)
            {
                var n = (all.Count - at + many - p - 1) / (many - p); // po równo, bez samotnej resztki na końcu
                pages.Add(new AlbumPage(all[at].Taken.Year, all[at].Taken.Month, w, h, Arrange(all.GetRange(at, n), w, h))); at += n;
            }
        }
        return pages;
    }

    /// <summary>Próbuje wszystkich podziałów na rzędy i na kolumny. Wygrywa ten, w którym zdjęcia są największe i najrówniejsze.</summary>
    static List<Placed> Arrange(List<MediaItem> photos, double w, double h)
    {
        int n = photos.Count, best = 0; var shape = photos.Select(i => i.Aspect).ToArray(); double top = -1; var across = true;
        for (var mask = 0; mask < 1 << (n - 1); mask++)
            foreach (var rows in new[] { true, false })
            {
                var score = Score(shape, mask, rows ? w : h, rows ? h : w, rows);
                if (score > top) { top = score; best = mask; across = rows; }
            }
        return Lay(photos, best, across, w, h);
    }

    /// <summary>„Długość” to kierunek, w którym zdjęcia stoją obok siebie; „w poprzek” to kierunek kolejnych rzędów albo kolumn.</summary>
    static (double Thick, double Lines) Measure(double[] shape, int mask, double length, bool rows, Span<double> line)
    {
        double sum = 0, thick = 0; int from = 0, lines = 0, n = shape.Length;
        for (var i = 0; i < n; i++)
        {
            sum += rows ? shape[i] : 1 / shape[i];
            if (i < n - 1 && (mask >> i & 1) == 0) continue;
            line[lines] = (length - Gap * (i - from)) / sum; thick += line[lines++]; from = i + 1; sum = 0;
        }
        return (thick, lines);
    }

    static double Score(double[] shape, int mask, double length, double across, bool rows)
    {
        Span<double> line = stackalloc double[Most]; var (thick, lines) = Measure(shape, mask, length, rows, line);
        var k = Math.Min(1, (across - Gap * (lines - 1)) / thick); if (k <= 0) return 0;
        double area = 0, small = double.MaxValue; var l = 0;
        for (var i = 0; i < shape.Length; i++)
        {
            var t = line[l] * k; var a = rows ? t * t * shape[i] : t * t / shape[i]; area += a; small = Math.Min(small, a);
            if ((mask >> i & 1) == 1) l++;
        }
        return area + small * shape.Length * .7;
    }

    static List<Placed> Lay(List<MediaItem> photos, int mask, bool rows, double w, double h)
    {
        double length = rows ? w : h, across = rows ? h : w; var shape = photos.Select(i => i.Aspect).ToArray();
        Span<double> line = stackalloc double[Most]; var (thick, lines) = Measure(shape, mask, length, rows, line);
        var k = Math.Min(1, (across - Gap * (lines - 1)) / thick);
        // Pustka znika przez przycięcie brzegów, dzięki temu strona jest pełna. Samotne zdjęcie zostaje całe.
        double fill = (across - Gap * (lines - 1)) / (thick * k), widen = 1; var most = photos.Count > 1 ? Crop : 1.14; fill = photos.Count > 1 || fill < most ? Math.Min(fill, most) : 1;
        if (k < 1 && (photos.Count > 1 || 1 / k < most)) widen = Math.Min(1 / k, most);
        var used = thick * k * fill + Gap * (lines - 1); double y = (across - used) / 2; int l = 0, from = 0; var result = new List<Placed>();
        while (from < photos.Count)
        {
            var to = from; while (to < photos.Count - 1 && (mask >> to & 1) == 0) to++;
            var thin = line[l] * k; var t = thin * fill; var sizes = Enumerable.Range(from, to - from + 1).Select(i => (rows ? shape[i] : 1 / shape[i]) * thin * widen).ToArray();
            var full = sizes.Sum() + Gap * (sizes.Length - 1); if (full > length) { var s = (length - Gap * (sizes.Length - 1)) / sizes.Sum(); for (var i = 0; i < sizes.Length; i++) sizes[i] *= s; full = length; }
            // Kilka pikseli do brzegu dopełniamy, żeby zdjęcia równały do tytułu.
            if (photos.Count > 1 && full < length && full > length * .95) { var s = (length - Gap * (sizes.Length - 1)) / sizes.Sum(); for (var i = 0; i < sizes.Length; i++) sizes[i] *= s; full = length; }
            var x = (length - full) / 2;
            for (var i = from; i <= to; i++) { var s = sizes[i - from]; result.Add(rows ? new Placed(photos[i], x, y, s, t) : new Placed(photos[i], y, x, t, s)); x += s + Gap; }
            y += t + Gap; from = to + 1; l++;
        }
        return result;
    }
}
