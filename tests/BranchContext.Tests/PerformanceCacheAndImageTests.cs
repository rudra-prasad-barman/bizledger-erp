using BizLayer.Services;
using SkiaSharp;
using BizLedger.Web.Services;

namespace BranchContext.Tests;

public sealed class MenuAccessCacheTests
{
    [Fact]
    public async Task Second_read_comes_from_memory_until_cleared()
    {
        var cache = new MenuAccessCache();
        var loads = 0;
        Task<string> Load() { loads++; return Task.FromResult("value-" + loads); }

        Assert.Equal("value-1", await cache.GetOrLoadAsync("menu-tree", 1, 7, Load));
        Assert.Equal("value-1", await cache.GetOrLoadAsync("menu-tree", 1, 7, Load));
        Assert.Equal(1, loads);

        cache.Clear();
        Assert.Equal("value-2", await cache.GetOrLoadAsync("menu-tree", 1, 7, Load));
    }

    [Fact]
    public async Task Users_and_kinds_are_kept_apart()
    {
        var cache = new MenuAccessCache();
        Assert.Equal("a", await cache.GetOrLoadAsync("menu-tree", 1, 7, () => Task.FromResult("a")));
        Assert.Equal("b", await cache.GetOrLoadAsync("menu-tree", 1, 8, () => Task.FromResult("b")));
        Assert.Equal("c", await cache.GetOrLoadAsync("permissions", 1, 7, () => Task.FromResult("c")));
        Assert.Equal("d", await cache.GetOrLoadAsync("menu-tree", 2, 7, () => Task.FromResult("d")));
    }
}

public sealed class ImageOptimizerTests
{
    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality = 100)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, quality);
        return data.ToArray();
    }

    private static SKBitmap Noise(int width, int height, byte alpha = 255)
    {
        var random = new Random(42);
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, new SKColor((byte)random.Next(256), (byte)(x % 256), (byte)(y % 256), alpha));
            }
        }

        return bitmap;
    }

    private static SKBitmap Decode(byte[] bytes) => SKBitmap.Decode(bytes);

    [Fact]
    public void Large_photo_is_scaled_down_and_saved_as_jpeg()
    {
        using var source = Noise(3000, 2000);
        var input = new UploadedImage(Encode(source, SKEncodedImageFormat.Png), ".png");

        var result = ImageOptimizer.Optimize(input, ImageUse.Photo);

        using var output = Decode(result.Content);
        Assert.Equal(".jpg", result.Extension);
        Assert.Equal(1600, output.Width);
        Assert.Equal(1067, output.Height);
        Assert.True(result.Content.Length < input.Content.Length);
    }

    [Fact]
    public void Picture_with_see_through_parts_stays_png()
    {
        using var source = Noise(2400, 1200, alpha: 128);
        var input = new UploadedImage(Encode(source, SKEncodedImageFormat.Png), ".png");

        var result = ImageOptimizer.Optimize(input, ImageUse.Photo);

        using var output = Decode(result.Content);
        Assert.Equal(".png", result.Extension);
        Assert.Equal(1600, output.Width);
        Assert.True(output.GetPixel(10, 10).Alpha < 255);
    }

    [Fact]
    public void Logo_is_always_png_and_at_most_320_pixels()
    {
        using var source = Noise(1024, 1024);
        var input = new UploadedImage(Encode(source, SKEncodedImageFormat.Jpeg, 95), ".jpg");

        var result = ImageOptimizer.Optimize(input, ImageUse.Logo);

        using var output = Decode(result.Content);
        Assert.Equal(".png", result.Extension);
        Assert.Equal(320, output.Width);
    }

    [Fact]
    public void Small_qr_code_is_kept_exactly_as_uploaded()
    {
        using var source = new SKBitmap(new SKImageInfo(300, 300, SKColorType.Rgba8888, SKAlphaType.Opaque));
        source.Erase(SKColors.White);
        for (var i = 0; i < 300; i += 20) { source.SetPixel(i, i, SKColors.Black); }
        var input = new UploadedImage(Encode(source, SKEncodedImageFormat.Png), ".png");

        var result = ImageOptimizer.Optimize(input, ImageUse.QrCode);

        Assert.Equal(".png", result.Extension);
        using var output = Decode(result.Content);
        Assert.Equal(300, output.Width);
        Assert.Equal(SKColors.Black, output.GetPixel(20, 20));
    }

    [Fact]
    public void Already_small_jpeg_is_not_made_bigger()
    {
        using var source = Noise(400, 300);
        var input = new UploadedImage(Encode(source, SKEncodedImageFormat.Jpeg, 50), ".jpg");

        var result = ImageOptimizer.Optimize(input, ImageUse.Photo);

        Assert.True(result.Content.Length <= input.Content.Length);
    }

    [Fact]
    public void Broken_file_is_returned_unchanged()
    {
        var input = new UploadedImage(new byte[] { 0xFF, 0xD8, 0xFF, 0x00, 0x01, 0xFF, 0xD9 }, ".jpg");

        var result = ImageOptimizer.Optimize(input, ImageUse.Photo);

        Assert.Same(input, result);
    }
}
