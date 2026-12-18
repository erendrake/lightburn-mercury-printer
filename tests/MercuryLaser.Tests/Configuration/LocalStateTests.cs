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
        LaserSettings settings = new() { Host = "192.168.1.43", LprQueue = "PS-ABCDEF-P1", SendMethod = SendMethod.Lpr };

        new LocalState().ApplyTo(settings);

        Assert.Equal("192.168.1.43", settings.Host);
        Assert.Equal("PS-ABCDEF-P1", settings.LprQueue);
        Assert.Equal(SendMethod.Lpr, settings.SendMethod);
    }

    [Fact]
    public void What_was_set_on_the_Settings_page_wins_over_the_settings_file()
    {
        LaserSettings settings = new();
        LocalState state = new() { Host = " 10.0.0.7 ", LprQueue = "PS-123456-P1", SendMethod = SendMethod.Raw };

        state.ApplyTo(settings);

        Assert.Equal("10.0.0.7", settings.Host);            // spaces typed by accident are dropped
        Assert.Equal("PS-123456-P1", settings.LprQueue);
        Assert.Equal(SendMethod.Raw, settings.SendMethod);
    }

    [Fact]
    public void Each_value_is_applied_on_its_own_and_blanks_do_not_count()
    {
        LaserSettings settings = new() { Host = "192.168.1.43", LprQueue = "PS-ABCDEF-P1" };
        LocalState state = new() { Host = "10.0.0.7", LprQueue = "   " };

        state.ApplyTo(settings);

        Assert.Equal("10.0.0.7", settings.Host);
        Assert.Equal("PS-ABCDEF-P1", settings.LprQueue);
        Assert.Equal(SendMethod.Lpr, settings.SendMethod);
    }

    [Fact]
    public void Only_the_connection_is_touched()
    {
        LaserSettings settings = new();
        new LocalState { Host = "10.0.0.7", LprQueue = "PS-123456-P1", SendMethod = SendMethod.Raw }.ApplyTo(settings);

        Assert.Equal(500, settings.Dpi);
        Assert.Equal(515, settings.LprPort);
        Assert.Equal(9100, settings.RawPort);
        Assert.Equal(597, settings.WorkspaceWidthMm);           // about 23.5 x 16 inches, measured on the laser
    }

    [Fact]
    public void The_connection_is_saved_and_comes_back()
    {
        LocalState state = new() { Host = "10.0.0.7", LprQueue = "PS-123456-P1", SendMethod = SendMethod.Raw, FollowLightBurn = true };

        Assert.True(state.Save(StatePath));
        LocalState loaded = LocalState.Load(StatePath);

        Assert.Equal("10.0.0.7", loaded.Host);
        Assert.Equal("PS-123456-P1", loaded.LprQueue);
        Assert.Equal(SendMethod.Raw, loaded.SendMethod);
        Assert.True(loaded.FollowLightBurn);
    }

    [Fact]
    public void A_bed_set_in_inches_becomes_the_workspace_in_millimetres()
    {
        LaserSettings settings = new();
        new LocalState { BedWidthInches = 20, BedDepthInches = 12.5 }.ApplyTo(settings);

        Assert.Equal(508, settings.WorkspaceWidthMm, 6);
        Assert.Equal(317.5, settings.WorkspaceHeightMm, 6);
    }

    [Theory]
    [InlineData(24.0, null)]                    // only half set
    [InlineData(30.0, 12.0)]                    // wider than the laser reaches
    [InlineData(0.0, 12.0)]
    public void A_bed_that_cannot_be_used_leaves_the_files_size(double? width, double? depth)
    {
        LaserSettings settings = new();
        new LocalState { BedWidthInches = width, BedDepthInches = depth }.ApplyTo(settings);

        Assert.Equal(597, settings.WorkspaceWidthMm);
        Assert.Equal(410, settings.WorkspaceHeightMm);
    }

    [Fact]
    public void The_bed_size_is_saved_and_comes_back()
    {
        Assert.True(new LocalState { BedWidthInches = 24.5, BedDepthInches = 12 }.Save(StatePath));
        LocalState loaded = LocalState.Load(StatePath);

        Assert.Equal(24.5, loaded.BedWidthInches);
        Assert.Equal(12, loaded.BedDepthInches);
    }

    [Fact]
    public void State_is_saved_to_the_file_it_was_read_from()
    {
        string path = Path.Combine(_folder, "state.json");
        LocalState state = LocalState.Load(path);
        state.LightBurnSecret = "secret";

        state.RememberUnits("in/s", "in");
        Assert.Equal(("secret", "in/s", "in"), Kept(path));

        state.ForgetPermission();
        Assert.Equal((null, "in/s", "in"), Kept(path));
    }

    private static (string? Secret, string? Speed, string? Distance) Kept(string path)
    {
        LocalState state = LocalState.Load(path);
        return (state.LightBurnSecret, state.LightBurnSpeedUnit, state.LightBurnDistanceUnit);
    }

    [Fact]
    public void State_saved_by_an_older_version_still_gives_the_send_method()
    {
        string path = Path.Combine(_folder, "state.json");
        File.WriteAllText(path, """{ "LightBurnSecret": "secret", "Host": "10.0.0.7", "SendMethod": "raw" }""");
        LocalState state = LocalState.Load(path);
        Assert.Equal(("secret", SendMethod.Raw), (state.LightBurnSecret, state.SendMethod));

        File.WriteAllText(path, """{ "Host": "10.0.0.7", "SendMethod": null }""");
        Assert.Null(LocalState.Load(path).SendMethod);

        state.Save();
        Assert.Contains("\"SendMethod\": \"raw\"", File.ReadAllText(path));        // and an older version can read it back
    }
}
