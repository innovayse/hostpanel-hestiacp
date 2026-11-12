using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Infrastructure;

/// <summary>
/// The rules the plugin relies on in the host's transport, checked with the SDK's contract helpers, and the proof that
/// the API client asks for the client of the server it talks to.
/// </summary>
public sealed class HestiaCpTransportContractTests
{
    /// <summary>A client that makes a request is not sent on to the address a redirect names.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Transport_RedirectIsNotFollowed()
    {
        var transport = new LoopbackTransport(null);

        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(transport.CreateClient);
    }

    /// <summary>A self signed certificate is refused unless the operator allowed it for the server.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Transport_SelfSignedIsRefusedByDefault()
    {
        await using var listener = SelfSignedListener.Start();

        await PanelTransportContract.AssertSelfSignedIsRefusedByDefaultAsync(
            new LoopbackTransport(null), ServerOf(listener));
    }

    /// <summary>The allowance applies to the host name and port of that server only.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Transport_SelfSignedIsAcceptedForTheServerOnly()
    {
        await using var listener = SelfSignedListener.Start();
        var server = ServerOf(listener);

        await PanelTransportContract.AssertSelfSignedIsAcceptedForTheServerOnlyAsync(
            new LoopbackTransport(server), server);
    }

    /// <summary>The API client takes the client of the server it sends to, never the plain one.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ApiClient_AsksTheTransportForTheClientOfTheServer()
    {
        var transport = new FakePanelTransport(new FakeHestiaPanel());
        var server = PluginHarness.Connection(FakeHestiaPanel.AccessKey);
        var client = new HestiaCpApiClient(transport, TimeProvider.System);

        await client.GetVersionAsync(server, CancellationToken.None);

        Assert.Equal(0, transport.PlainClients);
        Assert.Equal([server], transport.ServerClients);
    }

    /// <summary>Builds the connection of the local listener, over HTTPS on its port.</summary>
    /// <param name="listener">The listener with the self signed certificate.</param>
    /// <returns>The server.</returns>
    private static PanelServerConnection ServerOf(SelfSignedListener listener)
    {
        return new PanelServerConnection(
            1, "loopback", SelfSignedListener.HostName, null, listener.Port, true, null, null, null);
    }
}
