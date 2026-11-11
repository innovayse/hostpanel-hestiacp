using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>Checking a web domain before it is sent to the panel.</summary>
public sealed class HestiaCpDomainNameTests
{
    /// <summary>Ordinary domains, with sub domains, digits and inner hyphens, are valid.</summary>
    /// <param name="value">The domain.</param>
    [Theory]
    [InlineData("acme.example.test")]
    [InlineData("a-1.b2.example")]
    [InlineData("xn--80ak6aa92e.example")]
    public void IsValid_WellFormedDomain_IsTrue(string value)
    {
        Assert.True(HestiaCpDomainName.IsValid(value));
    }

    /// <summary>Anything that is not a host name with at least two labels is invalid.</summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("localhost")]
    [InlineData("-acme.example")]
    [InlineData("acme-.example")]
    [InlineData("acme..example")]
    [InlineData("acme.example.")]
    [InlineData("ac me.example")]
    [InlineData("acme.example/path")]
    [InlineData("acme.example\n")]
    [InlineData("acme_.example")]
    [InlineData("пример.example")]
    public void IsValid_BadValue_IsFalse(string? value)
    {
        Assert.False(HestiaCpDomainName.IsValid(value));
    }

    /// <summary>A label over 63 characters and a name over 253 are invalid.</summary>
    [Fact]
    public void IsValid_TooLong_IsFalse()
    {
        Assert.False(HestiaCpDomainName.IsValid(new string('a', 64) + ".example"));
        Assert.False(
            HestiaCpDomainName.IsValid(string.Join('.', Enumerable.Repeat(new string('a', 60), 5)) + ".example"));
    }
}
