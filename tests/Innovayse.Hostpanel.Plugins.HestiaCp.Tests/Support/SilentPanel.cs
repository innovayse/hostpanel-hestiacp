namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// A panel that takes the request and never answers: the response headers do not arrive until the call is cancelled.
/// </summary>
internal sealed class SilentPanel : HttpMessageHandler
{
    /// <summary>Gets a task that completes when the request has arrived and the panel has gone silent.</summary>
    public Task Waiting => _waiting.Task;

    /// <summary>Completes when the request has arrived.</summary>
    private readonly TaskCompletionSource _waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Waits until the request is cancelled.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Never returns normally.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _waiting.TrySetResult();
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("Unreachable: the wait only ends by cancellation.");
    }
}
