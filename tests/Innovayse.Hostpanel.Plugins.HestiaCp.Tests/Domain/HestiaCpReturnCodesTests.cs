using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>
/// Reading the return codes HestiaCP sends (every documented number) and classifying them as outcomes or not.
/// </summary>
public sealed class HestiaCpReturnCodesTests
{
    /// <summary>Every documented number reads as the code that keeps that number.</summary>
    /// <param name="body">The body the panel sends.</param>
    /// <param name="expected">The code it means.</param>
    [Theory]
    [InlineData("0", HestiaCpReturnCode.Ok)]
    [InlineData("1", HestiaCpReturnCode.InvalidArguments)]
    [InlineData("2", HestiaCpReturnCode.InvalidObject)]
    [InlineData("3", HestiaCpReturnCode.NotExist)]
    [InlineData("4", HestiaCpReturnCode.Exists)]
    [InlineData("5", HestiaCpReturnCode.Suspended)]
    [InlineData("6", HestiaCpReturnCode.Unsuspended)]
    [InlineData("7", HestiaCpReturnCode.InUse)]
    [InlineData("8", HestiaCpReturnCode.LimitReached)]
    [InlineData("9", HestiaCpReturnCode.Password)]
    [InlineData("10", HestiaCpReturnCode.Forbidden)]
    [InlineData("11", HestiaCpReturnCode.Disabled)]
    [InlineData("12", HestiaCpReturnCode.ParsingFailed)]
    [InlineData("13", HestiaCpReturnCode.DiskFull)]
    [InlineData("14", HestiaCpReturnCode.ServerBusy)]
    [InlineData("15", HestiaCpReturnCode.ConnectionFailed)]
    [InlineData("16", HestiaCpReturnCode.FtpDown)]
    [InlineData("17", HestiaCpReturnCode.DatabaseDown)]
    [InlineData("18", HestiaCpReturnCode.RrdFailed)]
    [InlineData("19", HestiaCpReturnCode.UpdateFailed)]
    [InlineData("20", HestiaCpReturnCode.RestartFailed)]
    [InlineData("21", HestiaCpReturnCode.ApiDisabled)]
    [InlineData("22", HestiaCpReturnCode.ApiAccessDenied)]
    public void TryParse_DocumentedNumber_ReadsTheCode(string body, HestiaCpReturnCode expected)
    {
        Assert.Equal(expected, HestiaCpReturnCodes.TryParse(body)?.Code);
    }

    /// <summary>Surrounding white space, such as a trailing newline, does not change the code.</summary>
    [Fact]
    public void TryParse_NumberWithWhiteSpace_ReadsTheCode()
    {
        Assert.Equal(HestiaCpReturnCode.NotExist, HestiaCpReturnCodes.TryParse(" 3\n")?.Code);
    }

    /// <summary>
    /// A whole number the panel does not document is unrecognized, and so are the plugin's own synthetic numbers.
    /// </summary>
    /// <param name="body">The body the panel sends.</param>
    [Theory]
    [InlineData("23")]
    [InlineData("99")]
    [InlineData("1000")]
    [InlineData("1001")]
    public void TryParse_UndocumentedNumber_IsUnrecognized(string body)
    {
        Assert.Equal(HestiaCpReturnCode.Unrecognized, HestiaCpReturnCodes.TryParse(body)?.Code);
    }

    /// <summary>A body that is not a whole number is not an answer of HestiaCP's API.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Error: authentication failed")]
    [InlineData("-1")]
    [InlineData("3.5")]
    [InlineData("<html></html>")]
    [InlineData("12345678901")]
    [InlineData("99999999999999999999")]
    public void TryParse_NotANumber_ReturnsNull(string? body)
    {
        Assert.Null(HestiaCpReturnCodes.TryParse(body));
    }

    /// <summary>
    /// The codes that describe the command itself are outcomes; a busy or broken server, a disabled subsystem, an
    /// object in use and an undocumented number are not.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="expected">Whether it is an outcome.</param>
    [Theory]
    [InlineData(HestiaCpReturnCode.Ok, true)]
    [InlineData(HestiaCpReturnCode.InvalidArguments, true)]
    [InlineData(HestiaCpReturnCode.InvalidObject, true)]
    [InlineData(HestiaCpReturnCode.NotExist, true)]
    [InlineData(HestiaCpReturnCode.Exists, true)]
    [InlineData(HestiaCpReturnCode.Suspended, true)]
    [InlineData(HestiaCpReturnCode.Unsuspended, true)]
    [InlineData(HestiaCpReturnCode.LimitReached, true)]
    [InlineData(HestiaCpReturnCode.Password, true)]
    [InlineData(HestiaCpReturnCode.Forbidden, true)]
    [InlineData(HestiaCpReturnCode.DiskFull, true)]
    [InlineData(HestiaCpReturnCode.InUse, false)]
    [InlineData(HestiaCpReturnCode.Disabled, false)]
    [InlineData(HestiaCpReturnCode.ParsingFailed, false)]
    [InlineData(HestiaCpReturnCode.ServerBusy, false)]
    [InlineData(HestiaCpReturnCode.ConnectionFailed, false)]
    [InlineData(HestiaCpReturnCode.FtpDown, false)]
    [InlineData(HestiaCpReturnCode.DatabaseDown, false)]
    [InlineData(HestiaCpReturnCode.RrdFailed, false)]
    [InlineData(HestiaCpReturnCode.UpdateFailed, false)]
    [InlineData(HestiaCpReturnCode.RestartFailed, false)]
    [InlineData(HestiaCpReturnCode.ApiDisabled, false)]
    [InlineData(HestiaCpReturnCode.ApiAccessDenied, false)]
    [InlineData(HestiaCpReturnCode.Unrecognized, false)]
    public void IsOutcome_Code_ClassifiesIt(HestiaCpReturnCode code, bool expected)
    {
        Assert.Equal(expected, HestiaCpReturnCodes.IsOutcome(code));
    }

    /// <summary>
    /// Only a disabled API and a refused call mean the server setting is wrong; a key without the permission does not.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="expected">Whether it is a rejected access.</param>
    [Theory]
    [InlineData(HestiaCpReturnCode.ApiDisabled, true)]
    [InlineData(HestiaCpReturnCode.ApiAccessDenied, true)]
    [InlineData(HestiaCpReturnCode.Forbidden, false)]
    [InlineData(HestiaCpReturnCode.NotExist, false)]
    [InlineData(HestiaCpReturnCode.Ok, false)]
    public void IsAccessRejected_Code_ClassifiesIt(HestiaCpReturnCode code, bool expected)
    {
        Assert.Equal(expected, HestiaCpReturnCodes.IsAccessRejected(code));
    }

    /// <summary>
    /// The number as printed travels with the code, also for an undocumented one, so a message can name it.
    /// </summary>
    [Fact]
    public void TryParse_UndocumentedNumber_KeepsTheNumber()
    {
        var reading = HestiaCpReturnCodes.TryParse("99");

        Assert.Equal(HestiaCpReturnCode.Unrecognized, reading?.Code);
        Assert.Equal(99, reading?.Number);
    }
}
