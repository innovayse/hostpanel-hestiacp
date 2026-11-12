using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// A transport over real sockets that behaves as the host's does for the two rules the contract checks: it follows no
/// redirect, and it trusts a self signed certificate only for the host name and port of a server the operator allowed,
/// never for any other request.
/// </summary>
internal sealed class LoopbackTransport : IPanelTransport
{
    /// <summary>The server the operator allowed a self signed certificate for, or <see langword="null"/>.</summary>
    private readonly PanelServerConnection? _allowed;

    /// <summary>Initializes the transport.</summary>
    /// <param name="allowed">
    /// The server whose self signed certificate is trusted, or <see langword="null"/> for none.
    /// </param>
    public LoopbackTransport(PanelServerConnection? allowed)
    {
        _allowed = allowed;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public HttpClient CreateClient(PanelServerConnection server)
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        if (_allowed is not null && server.ServerId == _allowed.ServerId)
        {
            handler.ServerCertificateCustomValidationCallback = (request, _, _, _) =>
                string.Equals(request.RequestUri?.Host, _allowed.Hostname, StringComparison.OrdinalIgnoreCase)
                && request.RequestUri?.Port == _allowed.Port;
        }

        return new HttpClient(handler);
    }
}
