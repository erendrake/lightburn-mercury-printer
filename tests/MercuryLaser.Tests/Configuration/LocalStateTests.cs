using MercuryLaser.Configuration;

namespace MercuryLaser.Tests.Configuration;

public sealed class LocalStateTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("state-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string StatePath => Path.Combine(_folder, "nested", "state.json");

    [Fact]
    public void A_missing_file_means_starting_fresh()
    {
        LocalState state = LocalState.Load(StatePath);

        Assert.Null(state.LightBurnSecret);
        Assert.False(state.FollowLightBurn);
        Assert.Null(state.LastFolder);
    }

    [Fact]
    public void What_is_saved_comes_back_and_the_folder_is_created_as_needed()
    {
        LocalState state = new() { LightBurnSecret = "aB3dE7fG9hJ1kL5m", FollowLightBurn = true, LastFolder = @"C:\Users\dad\Documents" };

        Assert.True(state.Save(StatePath));
        LocalState loaded = LocalState.Load(StatePath);

        Assert.Equal("aB3dE7fG9hJ1kL5m", loaded.LightBurnSecret);
        Assert.True(loaded.FollowLightBurn);
        Assert.Equal(@"C:\Users\dad\Documents", loaded.LastFolder);
    }

    [Fact]
    public void A_damaged_file_means_starting_fresh_not_crashing()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, "{ not json");

        Assert.Null(LocalState.Load(StatePath).LightBurnSecret);
    }

    [Fact]
    public void Saving_somewhere_impossible_returns_false_instead_of_throwing()
    {
        // A file where the folder should be.
        string blocker = Path.Combine(_folder, "blocker");
        File.WriteAllText(blocker, "x");

        Assert.False(new LocalState().Save(Path.Combine(blocker, "state.json")));
    }

    [Fact]
    public void The_default_place_is_the_persons_own_application_data_folder()
    {
        Assert.EndsWith(Path.Combine("LaserSend", "state.json"), LocalState.DefaultPath);
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LocalState.DefaultPath);
    }

    // ---- where the laser is, from the Settings page ----

    [Fact]
    public void Nothing_set_on_the_Settings_page_leaves_the_settings_file_in_charge()
    {
        LaserSettings settings = new() { Host = "192.168.1.43", LprQueue = "PS-ABCDEF-P1", SendMethod = "lpr" };

        new LocalState().ApplyTo(settings);

        Assert.Equal("192.168.1.43", settings.Host);
        Assert.Equal("PS-ABCDEF-P1", settings.LprQueue);
        Assert.Equal("lpr", settings.SendMethod);
    }

    [Fact]
    public void What_was_set_on_the_Settings_page_wins_over_the_settings_file()
    {
        LaserSettings settings = new();
        LocalState state = new() { Host = " 10.0.0.7 ", LprQueue = "PS-123456-P1", SendMethod = "raw" };

        state.ApplyTo(settings);

        Assert.Equal("10.0.0.7", settings.Host);            // spaces typed by accident are dropped
        Assert.Equal("PS-123456-P1", settings.LprQueue);
        Assert.Equal("raw", settings.SendMethod);
    }

    [Fact]
    public void Each_value_is_applied_on_its_own_and_blanks_do_not_count()
    {
        LaserSettings settings = new() { Host = "192.168.1.43", LprQueue = "PS-ABCDEF-P1" };
        LocalState state = new() { Host = "10.0.0.7", LprQueue = "   ", SendMethod = "" };

        state.ApplyTo(settings);

        Assert.Equal("10.0.0.7", settings.Host);
        Assert.Equal("PS-ABCDEF-P1", settings.LprQueue);
        Assert.Equal("lpr", settings.SendMethod);
    }

    [Fact]
    public void Only_the_connection_is_touched()
    {
        LaserSettings settings = new();
        new LocalState { Host = "10.0.0.7", LprQueue = "PS-123456-P1", SendMethod = "raw" }.ApplyTo(settings);

        Assert.Equal(500, settings.Dpi);
        Assert.Equal(515, settings.LprPort);
        Assert.Equal(9100, settings.RawPort);
        Assert.Equal("bottomLeft", settings.LightBurnOrigin);
        Assert.Equal(635, settings.WorkspaceWidthMm);
    }

    [Fact]
    public void The_connection_is_saved_and_comes_back()
    {
        LocalState state = new() { Host = "10.0.0.7", LprQueue = "PS-123456-P1", SendMethod = "raw", FollowLightBurn = true };

        Assert.True(state.Save(StatePath));
        LocalState loaded = LocalState.Load(StatePath);

        Assert.Equal("10.0.0.7", loaded.Host);
        Assert.Equal("PS-123456-P1", loaded.LprQueue);
        Assert.Equal("raw", loaded.SendMethod);
        Assert.True(loaded.FollowLightBurn);
    }
}
