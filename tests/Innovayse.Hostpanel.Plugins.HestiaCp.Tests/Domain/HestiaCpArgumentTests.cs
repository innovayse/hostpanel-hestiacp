using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>Deciding whether a value can be sent to the panel.</summary>
public sealed class HestiaCpArgumentTests
{
    /// <summary>Text without control characters can be sent, spaces and non ASCII letters included.</summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("acme")]
    [InlineData("Correct Horse 9!")]
    [InlineData("пароль")]
    public void IsSendable_PlainText_IsTrue(string value)
    {
        Assert.True(HestiaCpArgument.IsSendable(value));
    }

    /// <summary>
    /// A missing or empty value, and one with a line break, a tab or a null character, cannot be sent.
    /// </summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a\nb")]
    [InlineData("a\r\nb")]
    [InlineData("a\tb")]
    [InlineData("a\0b")]
    public void IsSendable_MissingOrWithControlCharacter_IsFalse(string? value)
    {
        Assert.False(HestiaCpArgument.IsSendable(value));
    }
}
