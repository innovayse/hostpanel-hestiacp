using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// The host's transport as the tests see it: a client with no base address that sends everything to the fake panel.
/// </summary>
internal sealed class FakePanelTransport : IPanelTransport
{
    /// <summary>The fake panel every client sends to.</summary>
    private readonly FakeHestiaPanel _panel;

    /// <summary>Initializes the transport.</summary>
    /// <param name="panel">The fake panel every client sends to.</param>
    public FakePanelTransport(FakeHestiaPanel panel)
    {
        _panel = panel;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        // The handler is shared across clients, as the host's pool is, so a client never disposes it.
        return new HttpClient(_panel, disposeHandler: false);
    }
}
