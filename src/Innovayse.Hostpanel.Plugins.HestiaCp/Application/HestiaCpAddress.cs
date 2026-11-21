using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Application;

/// <summary>
/// Builds the addresses of a HestiaCP server from the server connection the host stores. The base address (scheme, host,
/// port and the brackets of an IPv6 literal) comes from <see cref="PanelServerAddress"/>; this class only adds
/// HestiaCP's own default port and the paths of its API and login page.
/// </summary>
public static class HestiaCpAddress
{
    /// <summary>The port HestiaCP serves its panel and API on when the host has none saved.</summary>
    private const int DefaultPort = 8083;

    /// <summary>The path of the API endpoint.</summary>
    private const string ApiPath = "/api/";

    /// <summary>The path of the panel's login page.</summary>
    private const string LoginPath = "/login/";

    /// <summary>Builds the address of the API endpoint.</summary>
    /// <param name="server">The server the host saved: its host name, optional port and HTTPS setting are used.</param>
    /// <returns>The absolute address.</returns>
    /// <exception cref="HestiaCpServerSettingException">
    /// The saved host name is empty or is not a valid host name or address, or the saved port is outside the range of
    /// TCP ports.
    /// </exception>
    public static Uri ApiUri(PanelServerConnection server)
    {
        return Build(server, ApiPath);
    }

    /// <summary>
    /// Builds the address of the panel's login page: a plain address that carries no session or token.
    /// </summary>
    /// <param name="server">The server the host saved: its host name, optional port and HTTPS setting are used.</param>
    /// <returns>The absolute address.</returns>
    /// <exception cref="HestiaCpServerSettingException">
    /// The saved host name is empty or is not a valid host name or address, or the saved port is outside the range of
    /// TCP ports.
    /// </exception>
    public static string LoginUrl(PanelServerConnection server)
    {
        return Build(server, LoginPath).AbsoluteUri;
    }

    /// <summary>Builds an address on the panel.</summary>
    /// <param name="server">The server the host saved.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>The address.</returns>
    /// <exception cref="HestiaCpServerSettingException">The host or the port cannot name a panel.</exception>
    private static Uri Build(PanelServerConnection server, string path)
    {
        Uri baseAddress;
        try
        {
            baseAddress = PanelServerAddress.BaseUri(server, DefaultPort);
        }
        catch (ArgumentException)
        {
            throw new HestiaCpServerSettingException("The server host or port cannot name a HestiaCP panel.");
        }

        return new Uri(baseAddress, path);
    }
}
