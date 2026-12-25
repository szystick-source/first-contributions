using System.Globalization;
using System.Text.RegularExpressions;
using ImageMagick;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.QuickTime;
using SkiaSharp;

namespace Album.Core;

/// <summary>Czyta datę i wymiary. Pliki otwiera wyłącznie do odczytu.</summary>
public static partial class MetadataReader
{
    static readonly HashSet<string> Photos = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".heic", ".heif", ".gif", ".bmp" };
    static readonly HashSet<string> Films = new(StringComparer.OrdinalIgnoreCase) { ".mov", ".mp4", ".m4v" };

    public static MediaKind? KindOf(string path)
    {
        var ext = Path.GetExtension(path);
        return Photos.Contains(ext) ? MediaKind.Photo : Films.Contains(ext) ? MediaKind.Film : null;
    }

    public static bool IsHeic(string path) => Path.GetExtension(path).ToLowerInvariant() is ".heic" or ".heif";

    public static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);

    /// <summary>Rzuca IOException, gdy plik jest właśnie kopiowany; wtedy próbujemy później.</summary>
    public static MediaItem Read(string root, FileInfo file)
    {
        var kind = KindOf(file.Name)!.Value;
        using var stream = OpenRead(file.FullName);

        IReadOnlyList<MetadataExtractor.Directory> meta = [];
        try { meta = ImageMetadataReader.ReadMetadata(stream); }
        catch (Exception) { /* uszkodzony opis: zostaje nazwa pliku i data z dysku */ }

        int w = 0, h = 0; double seconds = 0;
        if (kind == MediaKind.Photo) (w, h) = PhotoSize(file.FullName, stream);
        else (w, h, seconds) = FilmSize(meta);

        return new MediaItem
        {
            Root = root,
            RelPath = Path.GetRelativePath(root, file.FullName),
            Size = file.Length,
            MTimeTicks = file.LastWriteTimeUtc.Ticks,
            Kind = kind,
            Taken = (kind == MediaKind.Film ? AppleFilmDate(stream) : null) ?? TakenFrom(meta) ?? (IsHeic(file.Name) ? HeicDate(stream) : null) ?? FromName(file.Name) ?? Earlier(file.LastWriteTime, file.CreationTime),
            Width = w, Height = h, Seconds = seconds,
            Broken = kind == MediaKind.Photo && w == 0,
        };
    }

    static (int, int) PhotoSize(string path, FileStream stream)
    {
        try
        {
            stream.Position = 0;
            if (IsHeic(path))
            {
                // libheif sam obraca zdjęcie, więc wymiary są już „po obrocie”.
                var info = new MagickImageInfo(stream);
                return ((int)info.Width, (int)info.Height);
            }
            using var codec = SKCodec.Create(new NoCloseStream(stream));
            if (codec is null) return (0, 0);
            var turned = (int)codec.EncodedOrigin >= 5;
            return turned ? (codec.Info.Height, codec.Info.Width) : (codec.Info.Width, codec.Info.Height);
        }
        catch (MagickException) { return (0, 0); }
    }

    static (int, int, double) FilmSize(IReadOnlyList<MetadataExtractor.Directory> meta)
    {
        int w = 0, h = 0; double seconds = 0;
        foreach (var d in meta)
        {
            if (d is QuickTimeTrackHeaderDirectory t &&
                t.TryGetInt32(QuickTimeTrackHeaderDirectory.TagWidth, out var tw) &&
                t.TryGetInt32(QuickTimeTrackHeaderDirectory.TagHeight, out var th) && tw > 0 && th > 0)
            {
                (w, h) = (tw, th);
                if (t.TryGetInt32(QuickTimeTrackHeaderDirectory.TagRotation, out var r) && Math.Abs(r) % 180 == 90) (w, h) = (th, tw);
            }
            if (d is QuickTimeMovieHeaderDirectory m && m.GetObject(QuickTimeMovieHeaderDirectory.TagDuration) is TimeSpan ts)
                seconds = ts.TotalSeconds;
        }
        return (w, h, seconds);
    }

    static DateTime? TakenFrom(IReadOnlyList<MetadataExtractor.Directory> meta)
    {
        foreach (var d in meta.OfType<ExifSubIfdDirectory>())
        {
            if (d.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var a) && Sane(a)) return a;
            if (d.TryGetDateTime(ExifDirectoryBase.TagDateTimeDigitized, out var b) && Sane(b)) return b;
        }
        foreach (var d in meta.OfType<QuickTimeMovieHeaderDirectory>())
            if (d.TryGetDateTime(QuickTimeMovieHeaderDirectory.TagCreated, out var t) && Sane(t))
                return DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime();
        return null;
    }

    /// <summary>
    /// iPhone zapisuje w nagłówku filmu godzinę lokalną z przesunięciem, np. 2023-07-14T18:20:00+0200.
    /// Ogólna data filmu jest w UTC i po edycji bywa datą eksportu, więc ta ma pierwszeństwo.
    /// </summary>
    static DateTime? AppleFilmDate(Stream s)
    {
        try
        {
            Span<byte> head = stackalloc byte[16];
            for (long at = 0; at + 8 <= s.Length;)
            {
                s.Position = at;
                if (s.ReadAtLeast(head, 8, false) < 8) return null;
                long size = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(head);
                if (size == 1) size = System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(head[8..]);
                if (size == 0) size = s.Length - at;
                if (size < 8) return null;
                if (head[4..8].SequenceEqual("moov"u8))
                {
                    var moov = new byte[Math.Min(size, 32 << 20)];
                    s.Position = at; s.ReadAtLeast(moov, moov.Length, false);
                    if (moov.AsSpan().IndexOf("com.apple.quicktime.creationdate"u8) < 0) return null;
                    var m = AppleDate().Match(System.Text.Encoding.Latin1.GetString(moov));
                    return m.Success && DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) && Sane(t) ? t : null;
                }
                at += size;
            }
        }
        catch (IOException) { }
        return null;
    }

    /// <summary>Drugie podejście: część plików HEIC ma dodatkowe bajty, na których ogólny czytnik się poddaje.</summary>
    static DateTime? HeicDate(Stream s)
    {
        try
        {
            s.Position = 0;
            using var img = new MagickImage(); img.Ping(s);
            var text = img.GetExifProfile()?.GetValue(ExifTag.DateTimeOriginal)?.Value;
            return DateTime.TryParseExact(text?.TrimEnd('\0', ' '), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) && Sane(t) ? t : null;
        }
        catch (MagickException) { return null; }
    }

    static bool Sane(DateTime t) => t.Year >= 1990 && t < DateTime.Now.AddDays(2);

    static DateTime? FromName(string name)
    {
        var m = DateInName().Match(name);
        return m.Success && DateTime.TryParseExact(m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value, "yyyyMMdd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) && Sane(t) ? t : null;
    }

    static DateTime Earlier(DateTime a, DateTime b) => a < b ? a : b;

    [GeneratedRegex(@"(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)[+-]\d\d:?\d\d")]
    private static partial Regex AppleDate();

    [GeneratedRegex(@"(?<!\d)((?:19|20)\d\d)[-_.]?(\d\d)[-_.]?(\d\d)(?!\d)")]
    private static partial Regex DateInName();

    sealed class NoCloseStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() { }
        public override int Read(byte[] b, int o, int c) => inner.Read(b, o, c);
        public override long Seek(long o, SeekOrigin s) => inner.Seek(o, s);
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }
}
