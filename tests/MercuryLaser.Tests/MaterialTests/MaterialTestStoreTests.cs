using MercuryLaser.MaterialTests;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.MaterialTests;

public class MaterialTestStoreTests
{
    [Fact]
    public void Presets_and_the_last_test_come_back()
    {
        using TempFolder folder = new();
        string path = folder.File("material-tests.json");
        MaterialTestSpec spec = MaterialTestPreset.BuiltIn[1].Spec with { Title = "Oak" };
        MaterialTestStore store = MaterialTestStore.Load(path);
        store.Last = spec;
        Assert.True(store.SavePreset(" Oak ", spec));
        Assert.True(store.SavePreset("oak", spec with { Passes = 2 }));

        MaterialTestStore again = MaterialTestStore.Load(path);
        Assert.Equal(spec, again.Last);
        Assert.Equal(2, Assert.Single(again.Saved).Spec.Passes);
        Assert.Equal(MaterialTestPreset.BuiltIn.Count + 1, again.All().Count);
        again.DeletePreset("OAK");
        Assert.Empty(MaterialTestStore.Load(path).Saved);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{ \"Saved\": null }")]
    [InlineData("{ \"Last\": { \"Rows\": null } }")]
    [InlineData("{ \"Saved\": [ null ] }")]
    [InlineData("{ \"Last\": { \"Mode\": \"Sideways\" } }")]
    public void A_damaged_file_means_starting_fresh(string text)
    {
        using TempFolder folder = new();
        string path = folder.File("material-tests.json");
        File.WriteAllText(path, text);
        MaterialTestStore store = MaterialTestStore.Load(path);
        Assert.Null(store.Last);
        Assert.Empty(store.Saved);
    }

    [Fact]
    public void A_built_in_preset_cannot_be_replaced()
    {
        using TempFolder folder = new();
        MaterialTestStore store = MaterialTestStore.Load(folder.File("material-tests.json"));
        Assert.Throws<InvalidOperationException>(() => store.SavePreset(MaterialTestPreset.BuiltIn[0].Name, new MaterialTestSpec()));
        Assert.Throws<InvalidOperationException>(() => store.SavePreset("  ", new MaterialTestSpec()));
    }
}
