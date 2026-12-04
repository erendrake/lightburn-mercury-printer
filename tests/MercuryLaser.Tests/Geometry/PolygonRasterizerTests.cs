using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Geometry;

public class PolygonRasterizerTests
{
    private static List<Point2> Square(double left, double top, double size) =>
        [new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size)];

    private static int CountSet(MonoBitmap bitmap)
    {
        int count = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap[x, y]) count++;
            }
        }
        return count;
    }

    [Fact]
    public void A_square_on_whole_pixels_fills_exactly_its_area()
    {
        MonoBitmap bitmap = new(20, 20);
        PolygonRasterizer.Fill(bitmap, left: 0, top: 0, [Square(5, 5, 10)], evenOdd: true);

        Assert.Equal(100, CountSet(bitmap));
        Assert.True(bitmap[5, 5]);
        Assert.True(bitmap[14, 14]);
        Assert.False(bitmap[4, 5]);
        Assert.False(bitmap[15, 5]);
        Assert.False(bitmap[5, 15]);
    }

    [Fact]
    public void A_pixel_is_filled_only_when_its_center_is_inside()
    {
        MonoBitmap bitmap = new(10, 10);
        // Covers x from 2.4 to 5.6: the centers at 2.5, 3.5, 4.5 and 5.5 are inside.
        List<Point2> shape = [new(2.4, 0), new(5.6, 0), new(5.6, 1), new(2.4, 1)];
        PolygonRasterizer.Fill(bitmap, 0, 0, [shape], evenOdd: true);

        Assert.Equal(new byte[] { 0b0011_1100, 0x00 }, bitmap.Row(0).ToArray());
    }

    [Fact]
    public void Left_and_top_say_where_the_bitmap_sits_on_the_page()
    {
        MonoBitmap bitmap = new(10, 10);
        PolygonRasterizer.Fill(bitmap, left: 100, top: 200, [Square(102, 203, 4)], evenOdd: true);

        Assert.Equal(16, CountSet(bitmap));
        Assert.True(bitmap[2, 3]);
        Assert.True(bitmap[5, 6]);
    }

    [Fact]
    public void Even_odd_makes_a_hole_where_one_shape_sits_inside_another()
    {
        MonoBitmap bitmap = new(20, 20);
        PolygonRasterizer.Fill(bitmap, 0, 0, [Square(0, 0, 20), Square(5, 5, 10)], evenOdd: true);

        Assert.Equal(400 - 100, CountSet(bitmap));
        Assert.False(bitmap[10, 10]);
        Assert.True(bitmap[2, 10]);
    }

    [Fact]
    public void Nonzero_keeps_an_inner_shape_filled_when_it_is_drawn_the_same_way_round()
    {
        MonoBitmap bitmap = new(20, 20);
        PolygonRasterizer.Fill(bitmap, 0, 0, [Square(0, 0, 20), Square(5, 5, 10)], evenOdd: false);

        Assert.Equal(400, CountSet(bitmap));
    }

    [Fact]
    public void Nonzero_makes_a_hole_when_the_inner_shape_is_drawn_the_other_way_round()
    {
        List<Point2> inner = Square(5, 5, 10);
        inner.Reverse();

        MonoBitmap bitmap = new(20, 20);
        PolygonRasterizer.Fill(bitmap, 0, 0, [Square(0, 0, 20), inner], evenOdd: false);

        Assert.Equal(300, CountSet(bitmap));
    }

    [Fact]
    public void A_triangle_fills_about_half_its_bounding_box()
    {
        MonoBitmap bitmap = new(100, 100);
        List<Point2> triangle = [new(0, 0), new(100, 0), new(0, 100)];
        PolygonRasterizer.Fill(bitmap, 0, 0, [triangle], evenOdd: true);

        Assert.InRange(CountSet(bitmap), 4900, 5100);
        Assert.True(bitmap[1, 1]);
        Assert.False(bitmap[98, 98]);
    }

    [Fact]
    public void Shapes_that_reach_past_the_bitmap_are_clipped_to_it()
    {
        MonoBitmap bitmap = new(10, 10);
        PolygonRasterizer.Fill(bitmap, 0, 0, [Square(-50, -50, 200)], evenOdd: true);

        Assert.Equal(100, CountSet(bitmap));
    }

    [Fact]
    public void A_shape_with_no_height_fills_nothing()
    {
        MonoBitmap bitmap = new(10, 10);
        List<Point2> flat = [new(0, 5), new(10, 5), new(0, 5)];
        PolygonRasterizer.Fill(bitmap, 0, 0, [flat], evenOdd: true);

        Assert.Equal(0, CountSet(bitmap));
    }

    [Fact]
    public void Filling_twice_only_adds_pixels()
    {
        MonoBitmap bitmap = new(20, 20);
        PolygonRasterizer.Fill(bitmap, 0, 0, [Square(0, 0, 5)], evenOdd: true);
        PolygonRasterizer.Fill(bitmap, 0, 0, [Square(10, 10, 5)], evenOdd: true);

        Assert.Equal(50, CountSet(bitmap));
    }
}
