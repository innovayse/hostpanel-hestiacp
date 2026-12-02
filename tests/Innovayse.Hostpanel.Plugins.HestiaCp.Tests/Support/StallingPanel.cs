using System.Net;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// A panel that sends HTTP 200 and the start of a body, then stops sending: the body never ends until the read is
/// cancelled.
/// </summary>
internal sealed class StallingPanel : HttpMessageHandler
{
    /// <summary>The stream the body is read from.</summary>
    private readonly StallingBodyStream _body = new("{\"acme\":");

    /// <summary>Gets a task that completes when the reader waits for a byte that never comes.</summary>
    public Task Stalled => _body.Stalled;

    /// <summary>Answers at once with the stalling body.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(_body),
            RequestMessage = request,
        };
        return Task.FromResult(response);
    }
}
