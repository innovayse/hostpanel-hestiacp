using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>Building the addresses of a HestiaCP server from the stored connection.</summary>
public sealed class HestiaCpAddressTests
{
    /// <summary>With no saved port the API is on HestiaCP's own port, over HTTPS when the server says so.</summary>
    [Fact]
    public void ApiUri_NoPort_UsesTheDefaultPortAndTheServersScheme()
    {
        Assert.Equal(
            "https://panel.example.test:8083/api/",
            HestiaCpAddress.ApiUri("panel.example.test", null, true).AbsoluteUri);
        Assert.Equal(
            "http://panel.example.test:8083/api/",
            HestiaCpAddress.ApiUri("panel.example.test", null, false).AbsoluteUri);
    }

    /// <summary>The lowest and the highest TCP ports are valid saved ports.</summary>
    /// <param name="port">The port.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(65535)]
    public void ApiUri_PortAtTheEdgeOfTheRange_IsHonoured(int port)
    {
        Assert.Equal(port, HestiaCpAddress.ApiUri("panel.example.test", port, true).Port);
    }

    /// <summary>A saved port is honoured.</summary>
    [Fact]
    public void ApiUri_SavedPort_UsesIt()
    {
        Assert.Equal(
            "https://panel.example.test:9443/api/",
            HestiaCpAddress.ApiUri("panel.example.test", 9443, true).AbsoluteUri);
    }

    /// <summary>The login address is the panel's login page, a plain address with no query.</summary>
    [Fact]
    public void LoginUrl_Server_IsThePlainLoginPage()
    {
        Assert.Equal(
            "https://panel.example.test:8083/login/", HestiaCpAddress.LoginUrl("panel.example.test", null, true));
    }

    /// <summary>An IPv6 literal is bracketed, so the address stays valid.</summary>
    [Fact]
    public void ApiUri_Ipv6Literal_IsBracketed()
    {
        Assert.Equal("https://[2001:db8::1]:8083/api/", HestiaCpAddress.ApiUri("2001:db8::1", null, true).AbsoluteUri);
    }

    /// <summary>
    /// A host that is empty or is not a host name is refused as a wrong server setting before any request is made.
    /// </summary>
    /// <param name="host">The host.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("bad host/with path")]
    public void ApiUri_InvalidHost_Throws(string host)
    {
        Assert.Throws<HestiaCpServerSettingException>(() => HestiaCpAddress.ApiUri(host, null, true));
    }

    /// <summary>A saved port outside 1 to 65535 is refused before any request is made.</summary>
    /// <param name="port">The port.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void ApiUri_PortOutOfRange_Throws(int port)
    {
        Assert.Throws<HestiaCpServerSettingException>(() => HestiaCpAddress.ApiUri("panel.example.test", port, true));
    }
}
