using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

public class JobOptionsTests
{
    private static readonly PenSetting[] OnePen = [new(500, 50)];

    [Fact]
    public void Default_options_write_RS65535()
    {
        DecodedJob job = JobDecoder.Decode(new JobWriter(500, "Job", OnePen).Finish(null));

        Assert.Equal(65535, job.AirMask);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Air_mask_is_written_as_given(int mask)
    {
        JobOptions options = new() { AirMask = mask };
        DecodedJob job = JobDecoder.Decode(new JobWriter(500, "Job", OnePen, options).Finish(null));

        Assert.Equal(mask, job.AirMask);
    }
}
