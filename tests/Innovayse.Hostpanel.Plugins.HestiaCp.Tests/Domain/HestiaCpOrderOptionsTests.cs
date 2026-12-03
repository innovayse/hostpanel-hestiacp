using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>The product options of an order: what is read, what is refused and what is left alone.</summary>
public sealed class HestiaCpOrderOptionsTests
{
    /// <summary>A product without options gets the panel's defaults and a queued certificate.</summary>
    [Fact]
    public void Read_NoOptions_IsTheDefault()
    {
        var problem = HestiaCpOrderOptions.Read(null, out var options);

        Assert.Equal(HestiaCpOptionProblem.None, problem);
        Assert.Equal(new HestiaCpOrderOptions(null, null, true), options);
        Assert.Equal(HestiaCpOrderOptions.Default, options);
    }

    /// <summary>A key the plugin does not know is ignored, as the SDK asks.</summary>
    [Fact]
    public void Read_UnknownKey_IsIgnored()
    {
        var problem = HestiaCpOrderOptions.Read(
            new Dictionary<string, string> { ["template"] = "anything" }, out var options);

        Assert.Equal(HestiaCpOptionProblem.None, problem);
        Assert.Equal(HestiaCpOrderOptions.Default, options);
    }

    /// <summary>Every option is read, trimmed.</summary>
    [Fact]
    public void Read_AllOptions_AreRead()
    {
        var values = new Dictionary<string, string>
        {
            [HestiaCpOrderOptions.IpAddressKey] = " 192.0.2.10 ",
            [HestiaCpOrderOptions.ShellKey] = "bash",
            [HestiaCpOrderOptions.LetsEncryptKey] = "No",
        };

        var problem = HestiaCpOrderOptions.Read(values, out var options);

        Assert.Equal(HestiaCpOptionProblem.None, problem);
        Assert.Equal(new HestiaCpOrderOptions("192.0.2.10", "bash", false), options);
    }

    /// <summary>The yes and no spellings of the certificate option.</summary>
    /// <param name="text">The option value.</param>
    /// <param name="expected">Whether the certificate is queued.</param>
    [Theory]
    [InlineData("yes", true)]
    [InlineData("TRUE", true)]
    [InlineData("no", false)]
    [InlineData("false", false)]
    public void Read_LetsEncrypt_AcceptsYesAndNo(string text, bool expected)
    {
        var problem = HestiaCpOrderOptions.Read(
            new Dictionary<string, string> { [HestiaCpOrderOptions.LetsEncryptKey] = text }, out var options);

        Assert.Equal(HestiaCpOptionProblem.None, problem);
        Assert.Equal(expected, options.LetsEncrypt);
    }

    /// <summary>A malformed option is reported, never repaired, and the options fall back to the default.</summary>
    /// <param name="key">The option key.</param>
    /// <param name="value">The option value.</param>
    /// <param name="expected">The problem reported.</param>
    [Theory]
    [InlineData("ipAddress", "", HestiaCpOptionProblem.IpAddress)]
    [InlineData("ipAddress", "example.test", HestiaCpOptionProblem.IpAddress)]
    [InlineData("ipAddress", "2001:db8::1", HestiaCpOptionProblem.IpAddress)]
    [InlineData("ipAddress", "192.0.2", HestiaCpOptionProblem.IpAddress)]
    [InlineData("ipAddress", "192.000.2.10", HestiaCpOptionProblem.IpAddress)]
    [InlineData("ipAddress", "192.0.2.10 -x", HestiaCpOptionProblem.IpAddress)]
    [InlineData("shell", "", HestiaCpOptionProblem.Shell)]
    [InlineData("shell", "/bin/bash", HestiaCpOptionProblem.Shell)]
    [InlineData("shell", "Bash", HestiaCpOptionProblem.Shell)]
    [InlineData("shell", "ba sh", HestiaCpOptionProblem.Shell)]
    [InlineData("shell", "ba\nsh", HestiaCpOptionProblem.Shell)]
    [InlineData("shell", "abcdefghijklmnopqrstuvwxyzabcdefg", HestiaCpOptionProblem.Shell)]
    [InlineData("letsEncrypt", "maybe", HestiaCpOptionProblem.LetsEncrypt)]
    [InlineData("letsEncrypt", "", HestiaCpOptionProblem.LetsEncrypt)]
    public void Read_MalformedOption_IsReported(string key, string value, HestiaCpOptionProblem expected)
    {
        var problem = HestiaCpOrderOptions.Read(new Dictionary<string, string> { [key] = value }, out var options);

        Assert.Equal(expected, problem);
        Assert.Equal(HestiaCpOrderOptions.Default, options);
    }
}
