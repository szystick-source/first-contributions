using Album.Core;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using ImageMagick;
using SkiaSharp;

namespace Album.Media;

/// <summary>Zamienia plik zdjęcia na obraz gotowy do pokazania: obrócony, w kolorach sRGB, pomniejszony.</summary>
public static class Decoder
{
    public static SKBitmap? Photo(string path, int maxSide)
    {
        using var stream = MetadataReader.OpenRead(path);
        return MetadataReader.IsHeic(path) ? Heic(stream, maxSide) : Common(stream, maxSide);
    }

    /// <summary>Mały obraz od razu, zanim będzie gotowy ostry. Tylko gdy plik ma w środku miniaturę o tych samych proporcjach.</summary>
    public static SKBitmap? Mini(string path, double aspect)
    {
        if (!MetadataReader.IsHeic(path)) return null;
        try
        {
            byte[] all; using (var f = MetadataReader.OpenRead(path)) { all = new byte[f.Length]; f.ReadExactly(all); }
            if (HeicMini.Swap(all) is not { } swapped) return null;
            using var stream = new MemoryStream(swapped); var b = Heic(stream, 480);
            if (Math.Abs((double)b.Width / b.Height / aspect - 1) < .06) return b;
            b.Dispose(); return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or MagickException or ArgumentException or IndexOutOfRangeException) { return null; }
    }

    static SKBitmap Heic(Stream stream, int maxSide)
    {
        using var image = new MagickImage(stream);
        if (Math.Max(image.Width, image.Height) > maxSide)
        {
            image.FilterType = FilterType.Triangle;
            image.Resize((uint)maxSide, (uint)maxSide);
        }
        image.TransformColorSpace(ColorProfiles.SRGB); // iPhone zapisuje w Display P3
        var raw = image.ToByteArray(MagickFormat.Bgra);
        var bmp = new SKBitmap(new SKImageInfo((int)image.Width, (int)image.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        System.Runtime.InteropServices.Marshal.Copy(raw, 0, bmp.GetPixels(), raw.Length);
        return bmp;
    }

    static SKBitmap? Common(Stream stream, int maxSide)
    {
        using var data = SKData.Create(stream);
        using var codec = SKCodec.Create(data);
        if (codec is null) return null;
        var full = codec.Info;
        var want = Math.Min(1f, maxSide / (float)Math.Max(full.Width, full.Height));
        var size = codec.GetScaledDimensions(want);
        using var srgb = SKColorSpace.CreateSrgb();
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul, srgb);
        using var raw = new SKBitmap(info);
        var result = codec.GetPixels(info, raw.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) return null;
        return Upright(raw, codec.EncodedOrigin, maxSide);
    }

    static SKBitmap Upright(SKBitmap src, SKEncodedOrigin origin, int maxSide)
    {
        var turned = (int)origin >= 5;
        var k = Math.Min(1f, maxSide / (float)Math.Max(src.Width, src.Height));
        int sw = Math.Max(1, (int)Math.Round(src.Width * k)), sh = Math.Max(1, (int)Math.Round(src.Height * k));
        var dst = new SKBitmap(new SKImageInfo(turned ? sh : sw, turned ? sw : sh, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(dst);
        c.Clear();
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: c.Translate(sw, 0); c.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: c.Translate(sw, sh); c.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: c.Translate(0, sh); c.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: c.RotateDegrees(90); c.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: c.Translate(sh, 0); c.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: c.Translate(sh, sw); c.RotateDegrees(-90); c.Scale(1, -1); break;
            case SKEncodedOrigin.LeftBottom: c.Translate(0, sw); c.RotateDegrees(-90); break;
        }
        using var image = SKImage.FromBitmap(src);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High };
        c.DrawImage(image, new SKRect(0, 0, sw, sh), paint);
        return dst;
    }

    public static Bitmap ToAvalonia(SKBitmap b) => new(PixelFormat.Bgra8888,
        b.AlphaType == SKAlphaType.Premul ? AlphaFormat.Premul : AlphaFormat.Unpremul,
        b.GetPixels(), new PixelSize(b.Width, b.Height), new Vector(96, 96), b.RowBytes);
}
