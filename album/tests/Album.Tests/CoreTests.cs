using System.Security.Cryptography;
using Album.Core;
using Album.Media;
using ImageMagick;
using SkiaSharp;

namespace Album.Tests;

/// <summary>Każdy test dostaje własny folder ze sztucznymi zdjęciami i osobny folder na dane programu.</summary>
public abstract class WithFolders : IDisposable
{
    protected readonly string Base = Directory.CreateTempSubdirectory("album-test-").FullName;
    protected string Photos => Path.Combine(Base, "zdjecia");
    protected string Data => Path.Combine(Base, "dane");
    protected WithFolders() { Directory.CreateDirectory(Photos); Directory.CreateDirectory(Data); }
    public virtual void Dispose() { try { Directory.Delete(Base, true); } catch (IOException) { } }

    /// <summary>Lewy górny róg czerwony, reszta niebieska: widać, czy obrót się zgadza.</summary>
    protected string Make(string name, DateTime? taken, int w = 320, int h = 240, ushort orientation = 1)
    {
        var path = Path.Combine(Photos, name); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var img = new MagickImage(MagickColors.Blue, (uint)w, (uint)h);
        using (var red = new MagickImage(MagickColors.Red, (uint)w / 2, (uint)h / 2)) img.Composite(red, 0, 0, CompositeOperator.Over);
        if (taken is { } t)
        {
            var p = new ExifProfile();
            p.SetValue(ExifTag.DateTimeOriginal, t.ToString("yyyy:MM:dd HH:mm:ss"));
            p.SetValue(ExifTag.Orientation, orientation);
            img.SetProfile(p); img.Orientation = (OrientationType)orientation;
        }
        img.Quality = 90; img.Write(path);
        return path;
    }

    protected Library Lib() => new(Photos, Path.Combine(Data, "spis.json"));

    protected Dictionary<string, string> Sums() => Directory.EnumerateFileSystemEntries(Photos, "*", SearchOption.AllDirectories)
        .ToDictionary(f => f, f => File.Exists(f) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))) + File.GetLastWriteTimeUtc(f).Ticks : "folder");

    protected static MediaItem Item(string name, DateTime t, int w = 4, int h = 3) => new() { RelPath = name, Size = name.Length * 31 + t.Day, MTimeTicks = 1, Kind = MediaKind.Photo, Taken = t, Width = w, Height = h };
}

public class LibraryTests : WithFolders
{
    [Fact]
    public void Sorts_by_date_taken_not_by_file_date()
    {
        Make("c.jpg", new(2021, 6, 1)); Make("a.jpg", new(2023, 1, 2)); Make("sub/b.jpg", new(2022, 3, 4));
        File.SetLastWriteTime(Path.Combine(Photos, "c.jpg"), new(2024, 1, 1));
        Assert.Equal(["c.jpg", "b.jpg", "a.jpg"], Lib().Scan().Items.Select(i => i.Name));
    }

    [Fact]
    public void Falls_back_to_date_in_name_then_to_file_date()
    {
        Make("Foto 2020-05-06 rano.png", null); var p = Make("bez.png", null); File.SetLastWriteTime(p, new(2019, 2, 3));
        var items = Lib().Scan().Items;
        Assert.Equal(new DateTime(2019, 2, 3), items[0].Taken); Assert.Equal(new DateTime(2020, 5, 6), items[1].Taken);
    }

    [Fact]
    public void Ignores_other_files_and_marks_broken_photo_without_crashing()
    {
        File.WriteAllText(Path.Combine(Photos, "a.txt"), "x"); File.WriteAllText(Path.Combine(Photos, "zly.heic"), "x"); File.WriteAllText(Path.Combine(Photos, "zly.jpg"), "x"); File.WriteAllBytes(Path.Combine(Photos, "pusty.jpg"), []);
        var items = Lib().Scan().Items;
        Assert.Equal(3, items.Count); Assert.All(items, i => Assert.True(i.Broken));
    }

    [Fact]
    public void Picks_up_added_and_removed_files_and_remembers_index()
    {
        Make("a.jpg", new(2021, 1, 1)); var lib = Lib(); Assert.Single(lib.Scan().Items);
        Make("b.jpg", new(2021, 1, 2)); Assert.Equal(2, lib.Scan().Items.Count);
        File.Delete(Path.Combine(Photos, "a.jpg")); Assert.Single(lib.Scan().Items);
        Assert.Equal("b.jpg", Lib().Scan().Items.Single().Name);
    }

    [Fact]
    public void Live_photo_is_one_memory()
    {
        MediaItem F(string n, MediaKind k, double s) => new() { RelPath = n, Size = 1, MTimeTicks = 0, Kind = k, Taken = new(2024, 1, 1), Seconds = s };
        var pair = typeof(Library).GetMethod("PairLivePhotos", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var r = ((IEnumerable<MediaItem>)pair.Invoke(null, [new[] { F("IMG_1.HEIC", MediaKind.Photo, 0), F("IMG_1.MOV", MediaKind.Film, 2.8), F("IMG_2.MOV", MediaKind.Film, 3) }])!).ToList();
        Assert.Equal(2, r.Count); Assert.NotNull(r.Single(i => i.Kind == MediaKind.Photo).MotionPath);
    }

    [Fact]
    public void Missing_folder_is_reported() => Assert.ThrowsAny<IOException>(() => new Library(Path.Combine(Base, "nie-ma"), Path.Combine(Data, "x.json")).Scan());
}

public class DecoderTests : WithFolders
{
    [Theory] // skąd po obrocie ma wyjść czerwony róg: (x, y) w ułamkach
    [InlineData(1, .1, .1)] [InlineData(2, .9, .1)] [InlineData(3, .9, .9)] [InlineData(4, .1, .9)]
    [InlineData(5, .1, .1)] [InlineData(6, .9, .1)] [InlineData(7, .9, .9)] [InlineData(8, .1, .9)]
    public void Jpeg_is_turned_upright(int orientation, double rx, double ry)
    {
        var p = Make("o.jpg", new(2022, 1, 1), 320, 240, (ushort)orientation);
        using var b = Decoder.Photo(p, 200)!;
        Assert.Equal(orientation >= 5, b.Height > b.Width);
        var c = b.GetPixel((int)(rx * b.Width), (int)(ry * b.Height));
        Assert.True(c.Red > 180 && c.Blue < 80, $"{c}");
        var item = Lib().Scan().Items.Single();
        Assert.Equal(orientation >= 5, item.Height > item.Width);
    }
}

/// <summary>Małe sztuczne pliki w formatach iPhone'a, zrobione przez narzedzia/generuj_zdjecia.py --probki.</summary>
public class IPhoneFileTests : WithFolders
{
    MediaItem Take(string name) { File.Copy(Path.Combine(AppContext.BaseDirectory, "probki", name), Path.Combine(Photos, name)); return Lib().Scan().Items.Single(); }

    [Theory] [InlineData("pion.HEIC")] [InlineData("ogon.HEIC")] // ogon: dodatkowe bajty na końcu pliku
    public void Heic_opens_upright_with_date(string name)
    {
        var i = Take(name);
        Assert.Equal(new DateTime(2023, 7, 14, 18, 20, 0), i.Taken); Assert.False(i.Broken); Assert.True(i.Height > i.Width);
        using var b = Decoder.Photo(i.FullPath, 200)!;
        Assert.True(b.Height > b.Width); var c = b.GetPixel(b.Width / 10, b.Height / 10); Assert.True(c.Red > 180 && c.Blue < 90, $"{c}");
    }

    [Fact]
    public void Film_uses_iphone_local_time_and_rotation()
    {
        var i = Take("film.MOV");
        Assert.Equal(new DateTime(2023, 7, 14, 23, 50, 0), i.Taken); Assert.Equal(MediaKind.Film, i.Kind); Assert.True(i.Height > i.Width); Assert.InRange(i.Seconds, 0.9, 1.2);
    }
}

public class PaginatorTests : WithFolders
{
    static List<MediaItem> Many(int n)
    {
        var r = new Random(3); var t = new DateTime(2017, 1, 1);
        return Enumerable.Range(0, n).Select(i => { t = t.AddHours(r.Next(1, 30)); var v = r.Next(3) == 0; return Item($"IMG_{i}.HEIC", t, v ? 3 : 4, v ? 4 : 3); }).ToList();
    }

    [Fact]
    public void Every_photo_is_placed_once_in_date_order()
    {
        var items = Many(5000);
        Assert.Equal(items, Paginator.Build(items).SelectMany(p => p.Photos).Select(p => p.Item));
    }

    [Fact]
    public void Photos_stay_on_page_and_do_not_overlap()
    {
        foreach (var (w, h) in new[] { (1120.0, 660.0), (700, 400), (1700, 860) })
            foreach (var page in Paginator.Build(Many(1000), w, h))
            {
                var r = page.Photos.Select(p => new Avalonia.Rect(p.X, p.Y, p.W, p.H)).ToList();
                Assert.All(r, a => Assert.True(a.X >= -.5 && a.Right <= w + .5 && a.Y >= -.5 && a.Bottom <= h + .5, $"{a}"));
                for (var i = 0; i < r.Count; i++) for (var j = i + 1; j < r.Count; j++) Assert.False(r[i].Deflate(.5).Intersects(r[j].Deflate(.5)));
                Assert.All(page.Photos, p => { Assert.True(p.W >= 90 && p.H >= 90, $"{p}"); Assert.True(p.Item.Taken.Month == page.Month && p.Item.Taken.Year == page.Year); Assert.InRange(p.W / p.H / p.Item.Aspect, 1 / Paginator.Crop / 1.06, Paginator.Crop * 1.06); });
            }
    }

    [Fact]
    public void Few_photos_fill_the_page_and_one_stays_whole()
    {
        double Used(int n) => Paginator.Build(Enumerable.Range(0, n).Select(i => Item($"m{i}.jpg", new DateTime(2023, 5, 1).AddHours(i))).ToList(), 1144, 705).Single().Photos.Sum(p => p.W * p.H) / (1144 * 705);
        foreach (var n in new[] { 2, 3, 4, 5, 6 }) Assert.True(Used(n) > .7, $"{n}: {Used(n):0.00}");
        var one = Paginator.Build([Item("sam.jpg", new(2023, 5, 1))], 1144, 705).Single().Photos.Single(); Assert.Equal(one.Item.Aspect, one.W / one.H, .01);
    }

    [Fact]
    public void Extreme_shapes_fit() // panoramy i wysokie zrzuty
    {
        var d = new DateTime(2023, 5, 1);
        var items = Enumerable.Range(0, 30).Select(i => Item($"p{i}.jpg", d.AddHours(i), i % 2 == 0 ? 9000 : 900, i % 2 == 0 ? 1800 : 2600)).ToList();
        foreach (var p in Paginator.Build(items, 1120, 660).SelectMany(p => p.Photos)) Assert.True(p.X >= -.5 && p.X + p.W <= 1120.5 && p.Y >= -.5 && p.Y + p.H <= 660.5);
    }
}

public class UserDataTests : WithFolders
{
    [Fact]
    public void Captions_and_favorites_survive_restart_and_folder_move()
    {
        var i = Item("IMG_1.HEIC", new(2023, 7, 1));
        var a = new UserData(Data); a.SetCaption(i, "Żółta łódka, „wreszcie” ✓"); a.ToggleFavorite(i); a.Flush();
        var b = new UserData(Data); var moved = i with { RelPath = "Inny/IMG_1.HEIC" };
        Assert.Equal("Żółta łódka, „wreszcie” ✓", b.Caption(moved)); Assert.True(b.IsFavorite(moved));
    }

    [Fact]
    public void Damaged_file_falls_back_to_copy()
    {
        var i = Item("a.jpg", new(2023, 7, 1));
        var a = new UserData(Data); a.SetCaption(i, "jeden"); a.Flush(); a.ToggleFavorite(i); a.Flush();
        File.WriteAllText(Path.Combine(Data, "album.json"), "{ urwane");
        Assert.Equal("jeden", new UserData(Data).Caption(i));
    }
}

public class HeicMiniTests
{
    static string Sample(string n) => Path.Combine(AppContext.BaseDirectory, "probki", n);
    [Fact]
    public void Small_picture_is_read_and_the_file_stays_untouched()
    {
        var before = File.ReadAllBytes(Sample("miniatura.HEIC"));
        using var b = Album.Media.Decoder.Mini(Sample("miniatura.HEIC"), 4 / 3.0);
        Assert.NotNull(b); Assert.Equal(160, b.Width);
        Assert.True(b.GetPixel(20, 60).Red > 120); Assert.True(b.GetPixel(140, 60).Blue > 120);
        Assert.Equal(before, File.ReadAllBytes(Sample("miniatura.HEIC")));
    }
    [Fact]
    public void No_small_picture_or_wrong_shape_or_rubbish_means_none()
    {
        Assert.Null(Album.Media.Decoder.Mini(Sample("pion.HEIC"), 1)); Assert.Null(Album.Media.Decoder.Mini(Sample("miniatura.HEIC"), .75));
        Assert.Null(Album.Media.HeicMini.Swap([1, 2, 3])); Assert.Null(Album.Media.HeicMini.Swap(new byte[200]));
    }
}

public class SeenTests : WithFolders
{
    [Fact]
    public void Longest_unseen_photos_come_back_from_many_years()
    {
        var all = Enumerable.Range(0, 400).Select(i => Item($"f{i}.jpg", new DateTime(2018, 1, 1).AddDays(i * 6))).ToList();
        var u = new UserData(Data); u.MarkSeen(all.Take(100)); u.Flush();
        var got = new UserData(Data).Forgotten(all, 24, 5);
        Assert.Equal(24, got.Count); Assert.Empty(got.Intersect(all.Take(100))); Assert.True(got.Select(i => i.Taken.Year).Distinct().Count() >= 4); Assert.Equal(got.OrderBy(i => i.Taken), got);
        u.MarkSeen(all); Assert.Empty(u.Forgotten(all));
    }
}

public class PolishTests
{
    [Theory]
    [InlineData(1, "1 zdjęcie")] [InlineData(3, "3 zdjęcia")] [InlineData(12, "12 zdjęć")] [InlineData(22, "22 zdjęcia")] [InlineData(112, "112 zdjęć")] [InlineData(0, "0 zdjęć")]
    public void Counts(int n, string s) => Assert.Equal(s, Polish.Contents(n, 0));
}

public class TonesTests : WithFolders
{
    [Fact]
    public void Colours_are_read_kept_and_led_by_the_real_ones()
    {
        using var b = new SkiaSharp.SKBitmap(120, 90); using (var c = new SkiaSharp.SKCanvas(b)) { c.Clear(new(200, 30, 30)); c.DrawRect(0, 45, 120, 45, new() { Color = new(20, 40, 160) }); }
        Make("a.jpg", new(2022, 1, 1)); var item = new Library(Photos, Path.Combine(Data, "x.json")).Scan().Items[0];
        var t = new Album.Media.Tones(Data); t.Learn(item, b); t.Save();
        var tone = new Album.Media.Tones(Data).Of(item)!; Assert.Equal(108, tone.Length); Assert.Equal(200, tone[0]); Assert.Equal(160, tone[^1]);
        var lead = Album.Media.Tones.Lead([tone]); Assert.Contains(lead, l => l.C.R > 150 && l.C.B < 80); Assert.Contains(lead, l => l.C.B > 130 && l.C.R < 60);
    }

    [Fact]
    public void Similar_moments_come_from_other_days_closest_first()
    {
        var t = new Album.Media.Tones(Data); var items = new List<MediaItem>();
        void Add(string n, DateTime d, byte r, byte b) { var i = Item(n, d); using var p = new SkiaSharp.SKBitmap(60, 60); p.Erase(new(r, 90, b)); t.Learn(i, p); items.Add(i); }
        Add("a.jpg", new(2023, 7, 1, 12, 0, 0), 240, 40); Add("seria.jpg", new(2023, 7, 1, 12, 1, 0), 240, 40); Add("dalej.jpg", new(2021, 8, 1), 215, 60); Add("blisko.jpg", new(2022, 8, 1), 238, 44); Add("inne.jpg", new(2022, 9, 1), 20, 230);
        Assert.Equal([3, 2], Album.UI.SimilarPane.Find(items, 0, t));
    }
}
