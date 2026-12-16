using System.Net;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn.Api;

public sealed class LightBurnFollowerTests : IDisposable
{
    private const string Secret = "aB3dE7fG9hJ1kL5m";

    private readonly string _folder = Directory.CreateTempSubdirectory("follower-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string SavedFile(string name)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, "x");
        return path;
    }

    private FollowUpdate Check(FakeLightBurnApi api, LaserSettings? settings = null, int windows = 1)
    {
        using LightBurnApiClient client = new(api, new Uri("http://127.0.0.1:19520/"), () => DateTimeOffset.UnixEpoch);
        return new LightBurnFollower(client, () => windows).Check(Secret, [_folder], settings ?? new LaserSettings());
    }

    [Fact]
    public void A_saved_file_reported_by_full_path_is_found()
    {
        string path = SavedFile("sign.lbrn2");

        FollowUpdate update = Check(FakeLightBurnApi.WithProject(path));

        Assert.Equal(new FollowUpdate(FollowState.FileFound, path, false, "Following LightBurn: sign.lbrn2"), update);
    }

    [Fact]
    public void A_saved_file_reported_by_name_only_is_found_in_the_search_folders()
    {
        string path = SavedFile("sign.lbrn2");

        FollowUpdate update = Check(FakeLightBurnApi.WithProject("sign.lbrn2"));

        Assert.Equal(FollowState.FileFound, update.State);
        Assert.Equal(path, update.FilePath);
    }

    [Fact]
    public void Unsaved_changes_are_flagged_and_explained()
    {
        string path = SavedFile("sign.lbrn2");

        FollowUpdate update = Check(FakeLightBurnApi.WithProject(path, modified: true));

        Assert.Equal(FollowState.FileFound, update.State);
        Assert.True(update.HasUnsavedChanges);
        Assert.Equal("LightBurn has unsaved changes to sign.lbrn2. Save there to include them.", update.Message);
    }

    [Fact]
    public void A_drawing_that_was_never_saved_asks_for_it_to_be_saved()
    {
        FollowUpdate update = Check(FakeLightBurnApi.WithProject("", modified: true, shapeCount: 4));

        Assert.Equal(FollowState.NothingSaved, update.State);
        Assert.Null(update.FilePath);
        Assert.Contains("has not been saved yet", update.Message);
    }

    [Fact]
    public void An_empty_LightBurn_says_nothing_is_open()
    {
        FollowUpdate update = Check(FakeLightBurnApi.WithProject("", shapeCount: 0));

        Assert.Equal(FollowState.NothingSaved, update.State);
        Assert.Equal("Nothing is open in LightBurn.", update.Message);
    }

    [Fact]
    public void A_file_that_cannot_be_found_is_named_with_what_to_do()
    {
        FollowUpdate update = Check(FakeLightBurnApi.WithProject("elsewhere.lbrn2"));

        Assert.Equal(FollowState.FileNotFound, update.State);
        Assert.Null(update.FilePath);
        Assert.Contains("\"elsewhere.lbrn2\"", update.Message);
        Assert.Contains("Open it once with the Open button", update.Message);
    }

    [Fact]
    public void LightBurn_being_closed_is_not_an_error()
    {
        FollowUpdate update = Check(FakeLightBurnApi.NotListening());

        Assert.Equal(FollowState.NotRunning, update.State);
        Assert.Contains("LightBurn is not answering", update.Message);
    }

    [Fact]
    public void A_rejected_secret_says_permission_is_needed_again()
    {
        FollowUpdate update = Check(FakeLightBurnApi.Answering(HttpStatusCode.Unauthorized, ""));

        Assert.Equal(FollowState.NotAuthorized, update.State);
        Assert.Contains("permission again", update.Message);
    }

    [Fact]
    public void Anything_else_going_wrong_is_passed_on_as_a_message()
    {
        FollowUpdate update = Check(FakeLightBurnApi.Answering(HttpStatusCode.InternalServerError));

        Assert.Equal(FollowState.Failed, update.State);
        Assert.Contains("500", update.Message);
    }

    // ---- the machine set up in LightBurn ----

    [Fact]
    public void A_machine_of_the_right_size_raises_nothing()
    {
        string path = SavedFile("sign.lbrn2");

        FollowUpdate update = Check(FakeLightBurnApi.WithMachine(path, 597, 410));

        // The fake names mm/s in the project's "units", which stands in when /api/units says nothing.
        Assert.Equal(new FollowUpdate(FollowState.FileFound, path, false, "Following LightBurn: sign.lbrn2",
                                      Units: DisplayUnits.Default), update);
        Assert.Null(update.SetupProblem);
    }

    [Fact]
    public void The_speed_units_come_from_api_units_first()
    {
        string path = SavedFile("sign.lbrn2");
        FakeLightBurnApi api = FakeLightBurnApi.ByPath(
            new FakeAnswer("/api/project", HttpStatusCode.OK, $$"""{ "filename": {{System.Text.Json.JsonSerializer.Serialize(path)}}, "shape_count": 1, "units": { "distance": "mm", "speed": "mm/s" } }"""),
            new FakeAnswer("/api/units", HttpStatusCode.OK, """{ "units": "in/min", "distance_units": "in" }"""));

        Assert.Equal(new DisplayUnits(SpeedUnit.InchesPerMinute, DistanceUnit.Inches), Check(api).Units);
    }

    [Fact]
    public void An_older_pairing_falls_back_to_the_projects_speed_label()
    {
        string path = SavedFile("sign.lbrn2");
        FakeLightBurnApi api = FakeLightBurnApi.ByPath(
            new FakeAnswer("/api/project", HttpStatusCode.OK, $$"""{ "filename": {{System.Text.Json.JsonSerializer.Serialize(path)}}, "shape_count": 1, "units": { "distance": "mm", "speed": "mm/min" } }"""),
            new FakeAnswer("/api/units", HttpStatusCode.Unauthorized, "{}"));

        FollowUpdate update = Check(api);

        Assert.Equal(FollowState.FileFound, update.State);
        Assert.Equal(new DisplayUnits(SpeedUnit.MillimetresPerMinute, DistanceUnit.Millimetres), update.Units);
    }

    [Fact]
    public void With_no_word_on_units_following_still_works_and_names_none()
    {
        string path = SavedFile("sign.lbrn2");
        FakeLightBurnApi api = FakeLightBurnApi.ByPath(new FakeAnswer("/api/project", HttpStatusCode.OK, $$"""{ "filename": {{System.Text.Json.JsonSerializer.Serialize(path)}}, "shape_count": 1 }"""));

        FollowUpdate update = Check(api);

        Assert.Equal(FollowState.FileFound, update.State);
        Assert.Null(update.Units);
    }

    [Fact]
    public void A_machine_of_the_wrong_size_is_flagged_and_the_file_is_still_followed()
    {
        string path = SavedFile("sign.lbrn2");

        FollowUpdate update = Check(FakeLightBurnApi.WithMachine(path, 300, 200, deviceName: "Diode"));

        Assert.Equal(FollowState.FileFound, update.State);
        Assert.Equal(path, update.FilePath);
        Assert.Equal("LightBurn's machine \"Diode\" is set to 300 x 200 mm. It should be 597 x 410 mm, " +
                     "the bed size in Laser Send's Settings, or the work will land in the wrong place. Fix it in LightBurn: Edit, Device Settings.",
                     update.SetupProblem);
    }

    [Fact]
    public void When_LightBurn_works_in_inches_the_wrong_machine_is_described_in_inches()
    {
        string path = SavedFile("sign.lbrn2");

        // The size is reported in millimetres whatever the units (seen on LightBurn 2.2.02).
        FollowUpdate update = Check(FakeLightBurnApi.WithMachine(path, 300, 200, units: "in", deviceName: "Diode"));

        Assert.Equal("LightBurn's machine \"Diode\" is set to 11.81 x 7.87 in. It should be 23.5 x 16.14 in, " +
                     "the bed size in Laser Send's Settings, or the work will land in the wrong place. Fix it in LightBurn: Edit, Device Settings.",
                     update.SetupProblem);
    }

    [Fact]
    public void The_wrong_machine_is_flagged_even_with_nothing_open_or_a_file_that_cannot_be_found()
    {
        FollowUpdate nothingOpen = Check(FakeLightBurnApi.WithMachine("", 300, 200));
        FollowUpdate notFound = Check(FakeLightBurnApi.WithMachine("elsewhere.lbrn2", 300, 200));

        Assert.Equal(FollowState.NothingSaved, nothingOpen.State);
        Assert.NotNull(nothingOpen.SetupProblem);
        Assert.Equal(FollowState.FileNotFound, notFound.State);
        Assert.NotNull(notFound.SetupProblem);
    }

    [Fact]
    public void The_machine_is_compared_with_the_settings_file_not_a_fixed_size()
    {
        string path = SavedFile("sign.lbrn2");
        LaserSettings smaller = new() { WorkspaceWidthMm = 300, WorkspaceHeightMm = 200 };

        Assert.Null(Check(FakeLightBurnApi.WithMachine(path, 300, 200), smaller).SetupProblem);
        Assert.NotNull(Check(FakeLightBurnApi.WithMachine(path, 635, 458), smaller).SetupProblem);
    }

    [Fact]
    public void Without_settings_the_machine_is_not_checked()
    {
        string path = SavedFile("sign.lbrn2");
        using LightBurnApiClient client = new(FakeLightBurnApi.WithMachine(path, 300, 200), new Uri("http://127.0.0.1:19520/"), () => DateTimeOffset.UnixEpoch);

        FollowUpdate update = new LightBurnFollower(client, () => 1).Check(Secret, [_folder], settings: null);

        Assert.Equal(FollowState.FileFound, update.State);
        Assert.Null(update.SetupProblem);
    }

    [Fact]
    public void When_LightBurn_cannot_be_asked_there_is_no_setup_verdict()
    {
        Assert.Null(Check(FakeLightBurnApi.NotListening()).SetupProblem);
        Assert.Null(Check(FakeLightBurnApi.Answering(HttpStatusCode.Unauthorized, "")).SetupProblem);
    }

    // ---- more than one LightBurn window ----

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void More_than_one_LightBurn_window_blocks_and_no_file_is_offered(int windows)
    {
        string path = SavedFile("sign.lbrn2");

        FollowUpdate update = Check(FakeLightBurnApi.WithProject(path), windows: windows);

        Assert.Equal(FollowState.SeveralWindows, update.State);
        Assert.Null(update.FilePath);
        Assert.Equal($"{windows} LightBurn windows are open. Laser Send can't tell which drawing you mean, " +
                     "so nothing can be sent. Close all but one.", update.Message);
    }

    [Fact]
    public void With_several_windows_open_LightBurn_is_not_even_asked()
    {
        FakeLightBurnApi api = FakeLightBurnApi.WithProject(SavedFile("sign.lbrn2"));

        Check(api, windows: 2);

        Assert.Empty(api.Requests);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]     // the count could not be found out: carry on as before
    public void One_window_or_an_unknown_count_follows_as_usual(int windows)
    {
        string path = SavedFile("sign.lbrn2");

        FollowUpdate update = Check(FakeLightBurnApi.WithProject(path), windows: windows);

        Assert.Equal(FollowState.FileFound, update.State);
        Assert.Equal(path, update.FilePath);
    }

    [Fact]
    public void Counting_real_LightBurn_windows_never_throws()
    {
        // Whatever is running on this machine, the answer is a count, not an exception.
        Assert.True(LightBurnWindows.Count() >= 0);
    }
}
