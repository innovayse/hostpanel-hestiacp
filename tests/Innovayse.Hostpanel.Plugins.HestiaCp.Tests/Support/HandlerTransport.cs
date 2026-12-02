using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>The host's transport as the tests see it, over any HTTP handler a test supplies.</summary>
internal sealed class HandlerTransport : IPanelTransport
{
    /// <summary>The handler every client sends to.</summary>
    private readonly HttpMessageHandler _handler;

    /// <summary>Initializes the transport.</summary>
    /// <param name="handler">The handler every client sends to.</param>
    public HandlerTransport(HttpMessageHandler handler)
    {
        _handler = handler;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient(PanelServerConnection server)
    {
        return CreateClient();
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        // The handler is shared across clients, as the host's pool is, so a client never disposes it.
        return new HttpClient(_handler, disposeHandler: false);
    }
}
