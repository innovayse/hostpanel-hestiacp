using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>Reading the sizes HestiaCP prints in megabytes.</summary>
public sealed class HestiaCpQuantityTests
{
    /// <summary>A printed number of megabytes becomes that many binary megabytes in bytes.</summary>
    /// <param name="printed">The printed size.</param>
    /// <param name="bytes">The expected size in bytes.</param>
    [Theory]
    [InlineData("0", 0L)]
    [InlineData("1", HestiaCpQuantity.BytesPerMegabyte)]
    [InlineData("1024", 1024L * HestiaCpQuantity.BytesPerMegabyte)]
    [InlineData("1.5", 3L * HestiaCpQuantity.BytesPerMegabyte / 2)]
    public void BytesFromMegabytes_Number_ConvertsToBytes(string printed, long bytes)
    {
        Assert.Equal(bytes, HestiaCpQuantity.BytesFromMegabytes(printed));
    }

    /// <summary>An unlimited, missing, negative or unreadable size is no size, not zero.</summary>
    /// <param name="printed">The printed size.</param>
    [Theory]
    [InlineData("unlimited")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("-5")]
    [InlineData("12 GB")]
    public void BytesFromMegabytes_NotASize_IsNull(string? printed)
    {
        Assert.Null(HestiaCpQuantity.BytesFromMegabytes(printed));
    }

    /// <summary>A printed whole number is that count.</summary>
    /// <param name="printed">The printed count.</param>
    /// <param name="count">The expected count.</param>
    [Theory]
    [InlineData("0", 0)]
    [InlineData("5", 5)]
    [InlineData("2147483647", int.MaxValue)]
    public void CountFrom_WholeNumber_IsTheCount(string printed, int count)
    {
        Assert.Equal(count, HestiaCpQuantity.CountFrom(printed));
    }

    /// <summary>An unlimited, missing, negative, fractional, too large or unreadable count is no count.</summary>
    /// <param name="printed">The printed count.</param>
    [Theory]
    [InlineData("unlimited")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    [InlineData("ten")]
    public void CountFrom_NotACount_IsNull(string? printed)
    {
        Assert.Null(HestiaCpQuantity.CountFrom(printed));
    }

    /// <summary>A size too large for a 64 bit number of bytes is no size, not an overflow.</summary>
    [Fact]
    public void BytesFromMegabytes_TooLargeForBytes_IsNull()
    {
        Assert.Null(HestiaCpQuantity.BytesFromMegabytes("99999999999999999999"));
        Assert.Null(HestiaCpQuantity.BytesFromMegabytes("79228162514264337593543950335"));
    }
}
