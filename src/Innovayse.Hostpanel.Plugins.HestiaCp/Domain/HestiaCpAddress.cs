using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>Builds the addresses of a HestiaCP server from the server connection the host stores.</summary>
public static class HestiaCpAddress
{
    /// <summary>The port HestiaCP serves its panel and API on when the host has none saved.</summary>
    private const int DefaultPort = 8083;

    /// <summary>The lowest TCP port number.</summary>
    private const int MinPort = 1;

    /// <summary>The highest TCP port number.</summary>
    private const int MaxPort = 65535;

    /// <summary>The path of the API endpoint.</summary>
    private const string ApiPath = "/api/";

    /// <summary>The path of the panel's login page.</summary>
    private const string LoginPath = "/login/";

    /// <summary>Builds the address of the API endpoint.</summary>
    /// <param name="host">The host name or address the panel answers on.</param>
    /// <param name="port">The saved port, or <see langword="null"/> for HestiaCP's own port, 8083.</param>
    /// <param name="useSsl"><see langword="true"/> for HTTPS, <see langword="false"/> for plain HTTP.</param>
    /// <returns>The absolute address.</returns>
    /// <exception cref="HestiaCpServerSettingException">
    /// <paramref name="host"/> is empty or is not a valid host name or address, or <paramref name="port"/> is
    /// outside the range of TCP ports.
    /// </exception>
    public static Uri ApiUri(string host, int? port, bool useSsl)
    {
        return Build(host, port, useSsl, ApiPath);
    }

    /// <summary>
    /// Builds the address of the panel's login page: a plain address that carries no session or token.
    /// </summary>
    /// <param name="host">The host name or address the panel answers on.</param>
    /// <param name="port">The saved port, or <see langword="null"/> for HestiaCP's own port, 8083.</param>
    /// <param name="useSsl"><see langword="true"/> for HTTPS, <see langword="false"/> for plain HTTP.</param>
    /// <returns>The absolute address.</returns>
    /// <exception cref="HestiaCpServerSettingException">
    /// <paramref name="host"/> is empty or is not a valid host name or address, or <paramref name="port"/> is outside
    /// the
    /// range of TCP ports.
    /// </exception>
    public static string LoginUrl(string host, int? port, bool useSsl)
    {
        return Build(host, port, useSsl, LoginPath).AbsoluteUri;
    }

    /// <summary>Builds an address on the panel.</summary>
    /// <param name="host">The host name or address.</param>
    /// <param name="port">The saved port, or <see langword="null"/> for the default.</param>
    /// <param name="useSsl">Whether to use HTTPS.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>The address.</returns>
    /// <exception cref="HestiaCpServerSettingException">The host or the port cannot name a panel.</exception>
    private static Uri Build(string host, int? port, bool useSsl, string path)
    {
        if (string.IsNullOrWhiteSpace(host) || Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            throw new HestiaCpServerSettingException("The server host is not a valid host name or address.");
        }

        if (port is < MinPort or > MaxPort)
        {
            throw new HestiaCpServerSettingException($"The server port is outside {MinPort} to {MaxPort}.");
        }

        var scheme = useSsl ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
        return new UriBuilder(scheme, host, port ?? DefaultPort, path).Uri;
    }
}
