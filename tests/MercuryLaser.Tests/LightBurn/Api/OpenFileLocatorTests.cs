using MercuryLaser.LightBurn.Api;

namespace MercuryLaser.Tests.LightBurn.Api;

public sealed class OpenFileLocatorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("locator-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

    private static string FileIn(string folder, string name)
    {
        string path = Path.Combine(folder, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void A_full_path_that_exists_is_the_answer_whatever_the_search_folders()
    {
        string path = FileIn(Folder("docs"), "sign.lbrn2");

        Assert.Equal(path, OpenFileLocator.Find(path, []));
    }

    [Fact]
    public void A_full_path_that_does_not_exist_is_not_found_even_if_the_name_exists_elsewhere()
    {
        string elsewhere = Folder("elsewhere");
        FileIn(elsewhere, "sign.lbrn2");
        string missing = Path.Combine(Folder("docs"), "sign.lbrn2");

        Assert.Null(OpenFileLocator.Find(missing, [elsewhere]));
    }

    [Fact]
    public void A_bare_name_is_looked_for_in_the_search_folders()
    {
        string first = Folder("first"), second = Folder("second");
        string path = FileIn(second, "sign.lbrn2");

        Assert.Equal(path, OpenFileLocator.Find("sign.lbrn2", [first, second]));
    }

    [Fact]
    public void When_two_folders_have_the_name_the_earlier_one_wins()
    {
        string first = Folder("first"), second = Folder("second");
        string wanted = FileIn(first, "sign.lbrn2");
        FileIn(second, "sign.lbrn2");

        Assert.Equal(wanted, OpenFileLocator.Find("sign.lbrn2", [first, second]));
    }

    [Fact]
    public void A_name_without_its_extension_still_finds_the_lbrn2_file()
    {
        string folder = Folder("docs");
        string path = FileIn(folder, "Big Laser Test File.lbrn2");

        Assert.Equal(path, OpenFileLocator.Find("Big Laser Test File", [folder]));
    }

    [Fact]
    public void A_relative_name_with_a_folder_part_is_matched_by_its_file_name()
    {
        string folder = Folder("docs");
        string path = FileIn(folder, "sign.lbrn2");

        Assert.Equal(path, OpenFileLocator.Find(Path.Combine("somewhere", "sign.lbrn2"), [folder]));
    }

    [Fact]
    public void Folders_that_are_missing_empty_or_null_are_skipped()
    {
        string folder = Folder("docs");
        string path = FileIn(folder, "sign.lbrn2");

        Assert.Equal(path, OpenFileLocator.Find("sign.lbrn2", [null, "", Path.Combine(_root, "no-such-folder"), folder]));
    }

    [Fact]
    public void Subfolders_are_not_searched()
    {
        string folder = Folder("docs");
        FileIn(Directory.CreateDirectory(Path.Combine(folder, "old")).FullName, "sign.lbrn2");

        Assert.Null(OpenFileLocator.Find("sign.lbrn2", [folder]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void No_name_means_nothing_to_find(string reported)
    {
        Assert.Null(OpenFileLocator.Find(reported, [_root]));
    }

    [Fact]
    public void A_name_found_nowhere_is_null()
    {
        Assert.Null(OpenFileLocator.Find("sign.lbrn2", [Folder("docs")]));
    }

    [Fact]
    public void The_usual_folders_are_documents_desktop_and_downloads()
    {
        IReadOnlyList<string> folders = OpenFileLocator.UsualFolders();

        Assert.Equal(3, folders.Count);
        Assert.EndsWith("Downloads", folders[2]);
    }
}
