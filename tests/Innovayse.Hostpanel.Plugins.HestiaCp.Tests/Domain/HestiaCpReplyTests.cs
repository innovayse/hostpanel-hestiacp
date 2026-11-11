using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Domain;

/// <summary>The two shapes of a command answer: data, or the code that says why there is none.</summary>
public sealed class HestiaCpReplyTests
{
    /// <summary>A success carries its value and the Ok code.</summary>
    [Fact]
    public void Success_CarriesTheValue()
    {
        var reply = HestiaCpReply<string>.Success("data");

        Assert.Equal(HestiaCpReturnCode.Ok, reply.Code);
        Assert.True(reply.TryGet(out var value));
        Assert.Equal("data", value);
    }

    /// <summary>A failure carries its code and no value.</summary>
    [Fact]
    public void Failure_CarriesTheCodeOnly()
    {
        var reply = HestiaCpReply<string>.Failure(HestiaCpReturnCode.NotExist);

        Assert.Equal(HestiaCpReturnCode.NotExist, reply.Code);
        Assert.False(reply.TryGet(out _));
    }

    /// <summary>A failure cannot be built with the code of a success.</summary>
    [Fact]
    public void Failure_WithOk_Throws()
    {
        Assert.Throws<ArgumentException>(() => HestiaCpReply<string>.Failure(HestiaCpReturnCode.Ok));
    }

    /// <summary>A success without a value is refused, so a success always carries its data.</summary>
    [Fact]
    public void Success_WithNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => HestiaCpReply<string>.Success(null!));
    }
}
