using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>Reading and classifying the return codes HestiaCP sends.</summary>
public class HestiaCpReturnCodesTests
{
    /// <summary>Every documented number reads as the code that keeps that number.</summary>
    /// <param name="body">The body the panel sends.</param>
    /// <param name="expected">The code it means.</param>
    [Theory]
    [InlineData("0", HestiaCpReturnCode.Ok)]
    [InlineData("2", HestiaCpReturnCode.InvalidObject)]
    [InlineData("3", HestiaCpReturnCode.NotExist)]
    [InlineData("4", HestiaCpReturnCode.Exists)]
    [InlineData("5", HestiaCpReturnCode.Suspended)]
    [InlineData("6", HestiaCpReturnCode.Unsuspended)]
    [InlineData("8", HestiaCpReturnCode.LimitReached)]
    [InlineData("9", HestiaCpReturnCode.Password)]
    [InlineData("10", HestiaCpReturnCode.Forbidden)]
    [InlineData("21", HestiaCpReturnCode.ApiDisabled)]
    [InlineData("22", HestiaCpReturnCode.ApiAccessDenied)]
    public void TryParse_DocumentedNumber_ReadsTheCode(string body, HestiaCpReturnCode expected)
    {
        Assert.Equal(expected, HestiaCpReturnCodes.TryParse(body));
    }

    /// <summary>Surrounding white space, such as a trailing newline, does not change the code.</summary>
    [Fact]
    public void TryParse_NumberWithWhiteSpace_ReadsTheCode()
    {
        Assert.Equal(HestiaCpReturnCode.NotExist, HestiaCpReturnCodes.TryParse(" 3\n"));
    }

    /// <summary>A whole number the panel does not document is unrecognized, and so are the plugin's own synthetic numbers.</summary>
    /// <param name="body">The body the panel sends.</param>
    [Theory]
    [InlineData("23")]
    [InlineData("99")]
    [InlineData("1000")]
    [InlineData("1001")]
    public void TryParse_UndocumentedNumber_IsUnrecognized(string body)
    {
        Assert.Equal(HestiaCpReturnCode.Unrecognized, HestiaCpReturnCodes.TryParse(body));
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
    public void TryParse_NotANumber_ReturnsNull(string? body)
    {
        Assert.Null(HestiaCpReturnCodes.TryParse(body));
    }

    /// <summary>The codes that mean the key may not do the thing are access denied; the others are not.</summary>
    /// <param name="code">The code.</param>
    /// <param name="expected">Whether it is access denied.</param>
    [Theory]
    [InlineData(HestiaCpReturnCode.AccessKeyRejected, true)]
    [InlineData(HestiaCpReturnCode.Forbidden, true)]
    [InlineData(HestiaCpReturnCode.ApiAccessDenied, true)]
    [InlineData(HestiaCpReturnCode.NotExist, false)]
    [InlineData(HestiaCpReturnCode.Password, false)]
    [InlineData(HestiaCpReturnCode.Ok, false)]
    public void IsAccessDenied_Code_ClassifiesIt(HestiaCpReturnCode code, bool expected)
    {
        Assert.Equal(expected, HestiaCpReturnCodes.IsAccessDenied(code));
    }
}
