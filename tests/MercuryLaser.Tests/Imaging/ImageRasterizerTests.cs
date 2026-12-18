using MercuryLaser.Geometry;
using MercuryLaser.Imaging;

namespace MercuryLaser.Tests.Imaging;

public class ImageRasterizerTests
{
    public static TheoryData<DitherMethod> AllMethods => [.. Enum.GetValues<DitherMethod>()];

    public static TheoryData<DitherMethod> Diffusers =>
        [DitherMethod.FloydSteinberg, DitherMethod.Jarvis, DitherMethod.Stucki, DitherMethod.Atkinson];

    private static GrayImage Solid(int width, int height, byte gray)
    {
        GrayImage image = new(width, height);
        Array.Fill(image.Pixels, gray);
        return image;
    }

    /// <summary>The picture drawn one picture pixel to one job pixel, with its corner at (atX, atY).</summary>
    private static MonoBitmap Draw(GrayImage image, DitherMethod method, int bitmapSize = 0, int atX = 0, int atY = 0)
    {
        MonoBitmap bitmap = new(Math.Max(bitmapSize, image.Width), Math.Max(bitmapSize, image.Height));
        ImageRasterizer.Draw(bitmap, 0, 0, image, Affine.ScaleThenMove(1, 1, atX, atY), method);
        return bitmap;
    }

    private static int Burned(MonoBitmap bitmap)
    {
        int count = 0;
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++)
                if (bitmap[x, y]) count++;
        return count;
    }

    [Theory]
    [MemberData(nameof(AllMethods))]
    public void Black_burns_every_pixel_and_white_none(DitherMethod method)
    {
        Assert.Equal(100, Burned(Draw(Solid(10, 10, 0), method)));
        Assert.Equal(0, Burned(Draw(Solid(10, 10, 255), method)));
    }

    [Theory]
    [MemberData(nameof(Diffusers))]
    [InlineData(DitherMethod.Ordered)]
    public void Middle_gray_burns_about_half(DitherMethod method)
    {
        double share = Burned(Draw(Solid(64, 64, 128), method)) / (64.0 * 64);

        Assert.InRange(share, 0.40, 0.55);
    }

    [Theory]
    [MemberData(nameof(Diffusers))]
    [InlineData(DitherMethod.Ordered)]
    public void Darker_gray_burns_more(DitherMethod method)
    {
        int light = Burned(Draw(Solid(64, 64, 200), method));
        int dark = Burned(Draw(Solid(64, 64, 60), method));

        Assert.True(dark > light * 2, $"dark {dark}, light {light}");
    }

    [Fact]
    public void Threshold_burns_only_what_is_darker_than_middle_gray()
    {
        Assert.Equal(64 * 64, Burned(Draw(Solid(64, 64, 120), DitherMethod.Threshold)));
        Assert.Equal(0, Burned(Draw(Solid(64, 64, 135), DitherMethod.Threshold)));
    }

    [Theory]
    [MemberData(nameof(AllMethods))]
    public void Nothing_outside_the_picture_is_burned(DitherMethod method)
    {
        MonoBitmap bitmap = Draw(Solid(20, 10, 100), method, bitmapSize: 60, atX: 20, atY: 30);

        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++)
                if (bitmap[x, y]) Assert.True(x is >= 20 and < 40 && y is >= 30 and < 40, $"burned at {x}, {y}");
        Assert.True(Burned(bitmap) > 0);
    }

    [Fact]
    public void A_picture_finer_than_the_job_is_averaged_not_picked_from()
    {
        // A checkerboard of single picture pixels, four of them to each job pixel each way: 50% gray.
        GrayImage board = new(256, 256);
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
                board[x, y] = (byte)((x + y) % 2 == 0 ? 0 : 255);
        MonoBitmap bitmap = new(64, 64);

        ImageRasterizer.Draw(bitmap, 0, 0, board, Affine.ScaleThenMove(0.25, 0.25, 0, 0), DitherMethod.Stucki);

        Assert.InRange(Burned(bitmap) / (64.0 * 64), 0.40, 0.60);
    }

    [Fact]
    public void A_mirrored_picture_is_drawn_mirrored()
    {
        GrayImage leftHalfBlack = Solid(10, 10, 255);
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 5; x++)
                leftHalfBlack[x, y] = 0;
        MonoBitmap bitmap = new(10, 10);

        ImageRasterizer.Draw(bitmap, 0, 0, leftHalfBlack, Affine.ScaleThenMove(-1, 1, 10, 0), DitherMethod.Threshold);

        for (int x = 0; x < 10; x++) Assert.Equal(x >= 5, bitmap[x, 3]);
    }

    [Fact]
    public void The_bitmap_can_start_anywhere_on_the_page()
    {
        MonoBitmap bitmap = new(10, 10);

        ImageRasterizer.Draw(bitmap, 100, 200, Solid(4, 4, 0), Affine.ScaleThenMove(1, 1, 103, 205), DitherMethod.Jarvis);

        Assert.Equal(16, Burned(bitmap));
        Assert.True(bitmap[3, 5]);
        Assert.True(bitmap[6, 8]);
        Assert.False(bitmap[7, 8]);
    }
}
