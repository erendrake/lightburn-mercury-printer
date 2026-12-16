using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Sending;

/// <summary>
/// The real print server's pages have never been seen, so these pages are made up. They
/// cover the ways an old setup page might carry the name: plain text, a form field, a
/// frame set, a page reached by a link.
/// </summary>
public class QueueNameFinderTests
{
    private static IReadOnlyList<string> Find(FakeWebPages pages)
    {
        using QueueNameFinder finder = new(pages);
        return finder.Find("192.168.1.43");
    }

    private static string Joined(IReadOnlyList<string> names) => string.Join(" | ", names);

    [Theory]
    [InlineData("Port Name: PS-1A2B3C-P1", "PS-1A2B3C-P1")]
    [InlineData("<input name=\"port\" value=\"PS-00c0ff-P1\">", "PS-00c0ff-P1")]
    [InlineData("<td>PS-123456-P1</td><td>PS-123456-P1</td>", "PS-123456-P1")]                // the same name twice counts once
    [InlineData("var name='PS-ABCDEF-P1';", "PS-ABCDEF-P1")]
    public void A_name_of_the_right_shape_is_picked_out_of_the_text(string text, string expected)
    {
        Assert.Equal(expected, Joined(QueueNameFinder.NamesIn(text)));
    }

    [Theory]
    [InlineData("The Port Name is the PS-xxxxxx-P1, x being the actual number.")]              // help text, not a name
    [InlineData("Server name: PS-1A2B3C")]                                                     // the server's name, not the port's
    [InlineData("PS-1A2B3C-P12")]
    [InlineData("XPS-1A2B3C-P1")]
    [InlineData("PS-1A2B-P1")]
    [InlineData("")]
    public void Things_that_only_look_a_bit_like_a_name_are_left_alone(string text)
    {
        Assert.Empty(QueueNameFinder.NamesIn(text));
    }

    [Fact]
    public void A_name_on_the_front_page_is_found_without_reading_further()
    {
        FakeWebPages pages = new FakeWebPages()
            .With("/", "<html>Port Name PS-1A2B3C-P1 <a href=\"/other.htm\">more</a></html>")
            .With("/other.htm", "nothing");

        Assert.Equal("PS-1A2B3C-P1", Joined(Find(pages)));
        Assert.Equal("192.168.1.43/", string.Join(" ", pages.Asked));
    }

    [Fact]
    public void A_name_inside_a_frame_is_found()
    {
        FakeWebPages pages = new FakeWebPages()
            .With("/", "<frameset><frame src=\"menu.htm\"><frame src='main.htm'></frameset>")
            .With("/menu.htm", "<a href=system.htm>System</a>")
            .With("/main.htm", "Welcome")
            .With("/system.htm", "<table><tr><td>Port Name</td><td>PS-1A2B3C-P1</td></tr></table>");

        Assert.Equal("PS-1A2B3C-P1", Joined(Find(pages)));
    }

    [Fact]
    public void Links_to_other_machines_pictures_and_scripts_that_go_nowhere_are_not_followed()
    {
        FakeWebPages pages = new FakeWebPages()
            .With("/", "<a href=\"http://www.trendnet.com/\">TRENDnet</a> <img src=\"logo.gif\"> <link href=\"style.css\"> " +
                       "<a href=\"javascript:void(0)\">x</a> <a href=\"#top\">top</a> <a href=\"system.htm\">System</a>")
            .With("/system.htm", "PS-1A2B3C-P1");

        Assert.Equal("PS-1A2B3C-P1", Joined(Find(pages)));
        Assert.Equal("192.168.1.43/ 192.168.1.43/system.htm", string.Join(" ", pages.Asked));
    }

    [Fact]
    public void Pages_that_point_at_each_other_do_not_go_round_for_ever()
    {
        FakeWebPages pages = new FakeWebPages()
            .With("/", "<a href=\"a.htm\">a</a>")
            .With("/a.htm", "<a href=\"b.htm\">b</a> <a href=\"/\">home</a>")
            .With("/b.htm", "<a href=\"a.htm\">a</a>");

        Assert.Empty(Find(pages));
        Assert.Equal(3, pages.Asked.Count);
    }

    [Fact]
    public void A_missing_page_along_the_way_is_skipped()
    {
        FakeWebPages pages = new FakeWebPages()
            .With("/", "<a href=\"gone.htm\">gone</a> <a href=\"system.htm\">System</a>")
            .With("/system.htm", "PS-1A2B3C-P1");

        Assert.Equal("PS-1A2B3C-P1", Joined(Find(pages)));
    }

    [Fact]
    public void Two_different_names_are_both_reported()
    {
        FakeWebPages pages = new FakeWebPages().With("/", "PS-1A2B3C-P1 and PS-1A2B3C-P2");

        Assert.Equal("PS-1A2B3C-P1 | PS-1A2B3C-P2", Joined(Find(pages)));
    }

    [Fact]
    public void Pages_with_no_name_give_nothing()
    {
        Assert.Empty(Find(new FakeWebPages().With("/", "<html>A router, not a print server.</html>")));
    }

    [Fact]
    public void Reading_stops_after_a_limited_number_of_pages()
    {
        FakeWebPages pages = new();
        for (int i = 0; i < 100; i++) pages.With(i == 0 ? "/" : $"/p{i}.htm", $"<a href=\"/p{i + 1}.htm\">next</a>");

        Assert.Empty(Find(pages));
        Assert.Equal(25, pages.Asked.Count);
    }

    [Fact]
    public void Nothing_at_the_address_is_an_error_that_says_where()
    {
        IOException error = Assert.Throws<IOException>(() => Find(new FakeWebPages { NothingThere = true }));

        Assert.Equal(
            "Could not open the print server's page at http://192.168.1.43/. Nothing answered there. " +
            "Check that the print server is switched on and that the address is right.", error.Message);
    }

    [Fact]
    public void A_page_that_asks_for_a_password_says_so()
    {
        IOException error = Assert.Throws<IOException>(() => Find(new FakeWebPages { AsksForPassword = true }));

        Assert.Contains("asks for a password", error.Message);
    }
}
