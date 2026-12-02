using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Infrastructure;

/// <summary>
/// The call deadline: a panel that never answers, or whose answer stops arriving, ends the call as a timeout failure
/// when the deadline passes on the injected clock, never as a success and never as a "not found". No real time passes.
/// </summary>
public sealed class HestiaCpApiClientTimeoutTests
{
    /// <summary>The clock the call deadline runs on; a test moves it to make the deadline pass.</summary>
    private readonly FakeTimeProvider _clock = new();

    /// <summary>A server connection with the fake's access key.</summary>
    private readonly PanelServerConnection _server = PluginHarness.Connection(FakeHestiaPanel.AccessKey);

    /// <summary>Headers that never arrive end the call as a timeout once the call timeout has passed.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task DeleteUserAsync_HeadersThatNeverArrive_ThrowsTimedOutWhenTheCallTimeoutPasses()
    {
        var panel = new SilentPanel();
        var client = new HestiaCpApiClient(new HandlerTransport(panel), _clock);
        var call = client.DeleteUserAsync(_server, "acme", CancellationToken.None);
        await panel.Waiting;

        _clock.Advance(HestiaCpApiClient.CallTimeout - TimeSpan.FromSeconds(1));
        Assert.False(call.IsCompleted);
        _clock.Advance(TimeSpan.FromSeconds(2));

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(() => call);
        Assert.Contains(nameof(PluginHttpFault.TimedOut), failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("panel.example.test", failure.ToString(), StringComparison.Ordinal);
        Assert.Null(failure.InnerException);
    }

    /// <summary>A body that stops arriving is cut off once the call timeout has passed, as a timeout failure.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListUsersAsync_BodyThatStopsArriving_ThrowsTimedOutWhenTheCallTimeoutPasses()
    {
        var panel = new StallingPanel();
        var client = new HestiaCpApiClient(new HandlerTransport(panel), _clock);
        var call = client.ListUsersAsync(_server, CancellationToken.None);
        await panel.Stalled;

        _clock.Advance(HestiaCpApiClient.CallTimeout - TimeSpan.FromSeconds(1));
        Assert.False(call.IsCompleted);
        _clock.Advance(TimeSpan.FromSeconds(2));

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(() => call);
        Assert.Contains(nameof(PluginHttpFault.TimedOut), failure.Message, StringComparison.Ordinal);
        Assert.Null(failure.InnerException);
    }

    /// <summary>A caller that cancels while the panel is silent gets the cancellation, not a timeout failure.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task DeleteUserAsync_CallerCancelsWhileTheHeadersStall_PropagatesTheCancellation()
    {
        using var cancel = new CancellationTokenSource();
        var panel = new SilentPanel();
        var client = new HestiaCpApiClient(new HandlerTransport(panel), _clock);
        var call = client.DeleteUserAsync(_server, "acme", cancel.Token);
        await panel.Waiting;

        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }
}
