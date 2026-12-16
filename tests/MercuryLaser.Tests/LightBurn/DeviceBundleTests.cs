using System.IO.Compression;
using System.Text.Json;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>
/// lightburn/Mercury.lbzip is the LightBurn device that gets dragged into dad's LightBurn:
/// a "User Bundle" Chris exported from LightBurn 2.2.02 on 2026-12-08. It is a zip with a
/// manifest and the device as JSON. These tests keep it in step with the code: if the table
/// size here changes, the device has to be exported again.
/// </summary>
public class DeviceBundleTests
{
    private static JsonElement Device()
    {
        using ZipArchive bundle = ZipFile.OpenRead(TestFiles.PathTo("Mercury.lbzip"));
        ZipArchiveEntry entry = bundle.Entries.Single(e => e.FullName.EndsWith(".lbdev", StringComparison.Ordinal));
        using Stream stream = entry.Open();
        using JsonDocument document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("DeviceList")[0].Clone();
    }

    [Fact]
    public void The_device_is_named_Mercury()
    {
        Assert.Equal("Mercury", Device().GetProperty("DisplayName").GetString());
    }

    [Fact]
    public void Its_working_size_is_the_table_in_the_code()
    {
        JsonElement device = Device();

        Assert.Equal(MercuryMachine.TableXmm, device.GetProperty("Width").GetDouble());
        Assert.Equal(MercuryMachine.TableYmm, device.GetProperty("Height").GetDouble());
    }

    [Fact]
    public void Its_origin_is_front_left()
    {
        // Neither mirror flag: the same two flags LightBurn copies into every file it saves,
        // and that LightBurnConverter.OriginOf reads back.
        JsonElement device = Device();

        Assert.False(device.GetProperty("MirrorX").GetBoolean());
        Assert.False(device.GetProperty("MirrorY").GetBoolean());
    }

    [Fact]
    public void It_is_a_device_LightBurn_does_not_try_to_talk_to()
    {
        Assert.Equal("None", Device().GetProperty("Type").GetString());
    }

    [Fact]
    public void The_manifest_tells_LightBurn_to_import_that_one_device()
    {
        using ZipArchive bundle = ZipFile.OpenRead(TestFiles.PathTo("Mercury.lbzip"));
        using Stream stream = bundle.GetEntry("LightBurnSoftware.json")!.Open();
        using JsonDocument document = JsonDocument.Parse(stream);
        JsonElement item = document.RootElement.GetProperty("LightBurnSoftware").GetProperty("manifest").EnumerateArray().Single();

        Assert.Equal("import-device", item.GetProperty("action").GetString());
        Assert.Equal("Mercury", item.GetProperty("name").GetString());
        Assert.NotNull(bundle.GetEntry(item.GetProperty("filename").GetString()!));
    }
}
