namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;

/// <summary>
/// The panel does not let the host's saved access key in: no usable key is saved, the server answered HTTP 401 or 403, or
/// the API is disabled or refuses this address. That is a wrong server setting, not an outcome for one account, so it is
/// raised for every operation; the connection test reports it as a failed authentication. The message never holds the key.
/// </summary>
public sealed class HestiaCpAccessRejectedException : HestiaCpProtocolException
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="message">What was refused, without the key or any part of the answer body.</param>
    public HestiaCpAccessRejectedException(string message)
        : base(message)
    {
    }
}
