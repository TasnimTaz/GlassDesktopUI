using Shell.Monitor.Helpers;
using Xunit;

namespace Shell.Tests;

public sealed class FormatHelperTests
{
    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(2048, "2 KB")]
    [InlineData(5 * 1024 * 1024, "5.0 MB")]
    [InlineData(2L * 1024 * 1024 * 1024, "2.0 GB")]
    public void FormatBytes_FormatsExpectedUnits(long bytes, string expected)
    {
        Assert.Equal(expected, FormatHelper.FormatBytes(bytes));
    }

    [Theory]
    [InlineData(500, "500 B/s")]
    [InlineData(4096, "4 KB/s")]
    [InlineData(3.5 * 1024 * 1024, "3.5 MB/s")]
    public void FormatRate_FormatsExpectedUnits(double rate, string expected)
    {
        Assert.Equal(expected, FormatHelper.FormatRate(rate));
    }

    [Theory]
    [InlineData(-5, "0%")]
    [InlineData(42.6, "43%")]
    [InlineData(120, "100%")]
    public void FormatPercent_ClampsAndFormats(double pct, string expected)
    {
        Assert.Equal(expected, FormatHelper.FormatPercent(pct));
    }
}
