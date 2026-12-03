using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>Which server addresses a user may host a domain on.</summary>
public sealed class HestiaCpSystemIpTests
{
    /// <summary>An address is found by itself and by the public address it is translated to.</summary>
    [Fact]
    public void Matches_ByAddressAndByNatAddress()
    {
        var ip = new HestiaCpSystemIp("10.0.0.5", "admin", false, "198.51.100.5");

        Assert.True(ip.Matches("10.0.0.5"));
        Assert.True(ip.Matches("198.51.100.5"));
        Assert.False(ip.Matches("10.0.0.6"));
        Assert.False(new HestiaCpSystemIp("10.0.0.5", "admin", false, null).Matches("198.51.100.5"));
    }

    /// <summary>A shared address is open to every user; a dedicated one only to its owner.</summary>
    [Fact]
    public void IsUsableBy_DedicatedOnlyForItsOwner()
    {
        Assert.True(new HestiaCpSystemIp("192.0.2.10", "admin", false, null).IsUsableBy("acme"));
        Assert.False(new HestiaCpSystemIp("192.0.2.11", "admin", true, null).IsUsableBy("acme"));
        Assert.True(new HestiaCpSystemIp("192.0.2.11", "acme", true, null).IsUsableBy("acme"));
    }
}
