using SkiaSharp;

namespace BizLedger.Web.Services;

/// <summary>What an uploaded image is used for; decides its largest size and how much it may be compressed.</summary>
public enum ImageUse
{
    /// <summary>Website car and fish-feed photos.</summary>
    Photo,
    /// <summary>Full-screen login background.</summary>
    Background,
    /// <summary>Company logo: always kept as sharp PNG.</summary>
    Logo,
    /// <summary>Payment QR code printed on invoices: never made blurry, only made smaller if it is huge.</summary>
    QrCode
}

/// <summary>
/// Makes uploaded images smaller before they are saved: large pictures are scaled down, phone photos are
/// turned the right way up, hidden data (camera, GPS location) is removed, and photos are saved as JPEG at good
/// quality. Pictures with see-through parts stay PNG. If the result is not smaller, the original is kept.
/// </summary>
public static class ImageOptimizer
{
    private sealed record Profile(int MaxSide, int JpegQuality, bool AlwaysPng, bool Lossless);

    private static Profile ProfileFor(ImageUse use) => use switch
    {
        ImageUse.Photo => new Profile(1600, 80, AlwaysPng: false, Lossless: false),
        ImageUse.Background => new Profile(1920, 86, AlwaysPng: false, Lossless: false),
        ImageUse.Logo => new Profile(320, 90, AlwaysPng: true, Lossless: true),
        ImageUse.QrCode => new Profile(1200, 95, AlwaysPng: false, Lossless: true),
        _ => throw new ArgumentOutOfRangeException(nameof(use))
    };

    public static UploadedImage Optimize(UploadedImage image, ImageUse use)
    {
        try
        {
            return OptimizeCore(image, ProfileFor(use)) ?? image;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The file already passed the type checks; if it cannot be re-encoded, keep it as uploaded.
            return image;
        }
    }

    private static UploadedImage? OptimizeCore(UploadedImage image, Profile profile)
    {
        using var data = SKData.CreateCopy(image.Content);
        using var codec = SKCodec.Create(data);
        // A small file can still unpack into a huge picture; past 40 megapixels keep the file as uploaded.
        if (codec is null || (long)codec.Info.Width * codec.Info.Height > 40_000_000)
        {
            return null;
        }

        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null)
        {
            return null;
        }

        using var upright = Upright(decoded, codec.EncodedOrigin);
        var source = upright ?? decoded;
        using var resized = ScaleDown(source, profile.MaxSide);
        var final = resized ?? source;

        var keepPng = profile.AlwaysPng || HasTransparency(final);
        // A lossless image (logo, QR) that came as PNG stays PNG; a lossless JPEG stays JPEG at high quality.
        var asPng = keepPng || (profile.Lossless && image.Extension == ".png");
        var quality = profile.Lossless ? 95 : profile.JpegQuality;

        using var encodedImage = SKImage.FromBitmap(final);
        using var encoded = encodedImage.Encode(asPng ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg, quality);
        if (encoded is null)
        {
            return null;
        }

        var bytes = encoded.ToArray();
        var changedShape = upright is not null || resized is not null;
        // Keep the original when re-saving would not make it smaller (unless it had to be turned or scaled).
        if (!changedShape && bytes.LongLength >= image.Content.LongLength)
        {
            return null;
        }

        return new UploadedImage(bytes, asPng ? ".png" : ".jpg");
    }

    private static SKBitmap? ScaleDown(SKBitmap source, int maxSide)
    {
        var longest = Math.Max(source.Width, source.Height);
        if (longest <= maxSide)
        {
            return null;
        }

        var scale = (double)maxSide / longest;
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        return source.Resize(info, new SKSamplingOptions(SKCubicResampler.Mitchell));
    }

    /// <summary>Phone cameras store "rotate me" in the photo data; apply it, because re-saving drops that note.</summary>
    private static SKBitmap? Upright(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return null;
        }

        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = swap ? source.Height : source.Width;
        var height = swap ? source.Width : source.Height;
        var result = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(OriginMatrix(origin, source.Width, source.Height));
        using (var image = SKImage.FromBitmap(source))
        {
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        }
        canvas.Flush();
        return result;
    }

    private static SKMatrix OriginMatrix(SKEncodedOrigin origin, int w, int h) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity
    };

    private static bool HasTransparency(SKBitmap bitmap)
    {
        if (bitmap.AlphaType == SKAlphaType.Opaque)
        {
            return false;
        }

        // Check every pixel's alpha; images here are at most 1920 px, so this is quick.
        using var pixmap = bitmap.PeekPixels();
        if (pixmap is null)
        {
            return true;
        }

        for (var y = 0; y < pixmap.Height; y++)
        {
            for (var x = 0; x < pixmap.Width; x++)
            {
                if (pixmap.GetPixelColor(x, y).Alpha < 255)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
