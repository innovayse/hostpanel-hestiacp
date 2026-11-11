namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;

/// <summary>
/// The server answered, but not the way HestiaCP's API does: an HTTP error status, or a body that is neither a return
/// code nor the JSON that was asked for. The outcome of the command is unknown, so it is raised instead of answered.
/// The
/// message names the command and the status only, never the body, which may carry a user name, a domain or a secret.
/// </summary>
public sealed class HestiaCpProtocolException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="message">What was wrong with the answer, without any part of its body.</param>
    public HestiaCpProtocolException(string message)
        : base(message)
    {
    }
}
