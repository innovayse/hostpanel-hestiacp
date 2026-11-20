using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>Checking the shape of the access key before it is sent to the panel.</summary>
public sealed class HestiaCpAccessKeyTests
{
    /// <summary>The key id of the right length, built from the constant so the test names the rule.</summary>
    private static readonly string Id = new('a', HestiaCpAccessKey.IdLength);

    /// <summary>The secret of the right length.</summary>
    private static readonly string Secret = new('b', HestiaCpAccessKey.SecretLength);

    /// <summary>An id of 20 and a secret of 40 characters joined by one colon is a valid key.</summary>
    [Fact]
    public void IsValid_IdAndSecretOfTheRightLengths_IsTrue()
    {
        Assert.True(HestiaCpAccessKey.IsValid(Id + ":" + Secret));
        Assert.True(HestiaCpAccessKey.IsValid(FakeHestiaPanel.AccessKey));
    }

    /// <summary>A missing key, a wrong length, a missing or extra colon and a control character are not valid.</summary>
    /// <param name="value">The saved key.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("KEYID1234:synthetic-secret-value")]
    [InlineData("aaaaaaaaaaaaaaaaaaaabbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")]
    [InlineData("aaaaaaaaaaaaaaaaaaa:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa:bbbbbbbbbbbbbbbbbbbb:bbbbbbbbbbbbbbbbbbbb")]
    public void IsValid_BadShape_IsFalse(string? value)
    {
        Assert.False(HestiaCpAccessKey.IsValid(value));
    }

    /// <summary>A key of the right shape with a control character in it is not valid.</summary>
    [Fact]
    public void IsValid_ControlCharacter_IsFalse()
    {
        Assert.False(HestiaCpAccessKey.IsValid(Id + ":" + Secret[..^1] + "\n"));
    }
}
