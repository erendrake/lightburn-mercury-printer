using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Geometry;

public class AffineTests
{
    [Fact]
    public void Identity_leaves_points_alone()
    {
        Assert.Equal(new Point2(3, 4), Affine.Identity.Apply(3, 4));
    }

    [Fact]
    public void Apply_uses_the_six_numbers_in_file_order()
    {
        // x' = 2x + 0y + 10,  y' = 0x + 3y + 20
        Affine scaleAndMove = new(2, 0, 0, 3, 10, 20);

        Assert.Equal(new Point2(12, 26), scaleAndMove.Apply(1, 2));
        Assert.Equal(new Point2(12, 26), scaleAndMove.Apply(new Point2(1, 2)));
    }

    [Fact]
    public void Apply_handles_rotation()
    {
        Affine quarterTurn = new(0, 1, -1, 0, 0, 0);        // (1, 0) goes to (0, 1)

        Assert.Equal(new Point2(0, 1), quarterTurn.Apply(1, 0));
        Assert.Equal(new Point2(-1, 0), quarterTurn.Apply(0, 1));
    }

    [Fact]
    public void Then_applies_this_transform_first_and_the_outer_one_second()
    {
        Affine doubleIt = new(2, 0, 0, 2, 0, 0);
        Affine moveIt = new(1, 0, 0, 1, 10, 0);

        Assert.Equal(new Point2(12, 2), doubleIt.Then(moveIt).Apply(1, 1));      // (1,1) -> (2,2) -> (12,2)
        Assert.Equal(new Point2(22, 2), moveIt.Then(doubleIt).Apply(1, 1));      // (1,1) -> (11,1) -> (22,2)
    }

    [Theory]
    [InlineData("1 0 0 1 95.145264 -103.09549")]       // as LightBurn writes it
    [InlineData("1,0,0,1,95.145264,-103.09549")]       // as XPS writes it
    public void Parse_reads_spaces_or_commas(string text)
    {
        Assert.Equal(new Affine(1, 0, 0, 1, 95.145264, -103.09549), Affine.Parse(text));
    }

    [Fact]
    public void Parse_rejects_the_wrong_number_of_values()
    {
        Assert.Throws<InvalidDataException>(() => Affine.Parse("1 0 0 1"));
    }

    [Fact]
    public void Inverse_undoes_the_transform()
    {
        Affine skewed = new(2, 0.5, -1, 3, 10, -4);

        Point2 back = skewed.Inverse().Apply(skewed.Apply(7, -3));

        Assert.Equal(7, back.X, 9);
        Assert.Equal(-3, back.Y, 9);
    }

    [Fact]
    public void A_flat_transform_has_no_inverse()
    {
        Assert.Throws<InvalidOperationException>(() => new Affine(1, 2, 2, 4, 0, 0).Inverse());
    }
}
