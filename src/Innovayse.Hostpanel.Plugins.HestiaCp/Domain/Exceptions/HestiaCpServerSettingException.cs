namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Exceptions;

/// <summary>
/// The host saved a server setting that cannot name a HestiaCP panel: a host that is not a host name or an address, or
/// a
/// port outside the range of TCP ports. It is a wrong setting, not an outcome for an account, so it is raised before
/// any
/// request; the connection test reports it as an unreachable panel.
/// </summary>
public sealed class HestiaCpServerSettingException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="message">Which setting is wrong, without its value.</param>
    public HestiaCpServerSettingException(string message)
        : base(message)
    {
    }
}
