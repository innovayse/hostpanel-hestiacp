namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>Builds the addresses of a HestiaCP server from the server connection the host stores.</summary>
public static class HestiaCpAddress
{
    /// <summary>The port HestiaCP serves its panel and API on when the host has none saved.</summary>
    public const int DefaultPort = 8083;

    /// <summary>The highest TCP port number.</summary>
    private const int MaxPort = 65535;

    /// <summary>The path of the API endpoint.</summary>
    private const string ApiPath = "/api/";

    /// <summary>The path of the panel's login page.</summary>
    private const string LoginPath = "/login/";

    /// <summary>Builds the address of the API endpoint.</summary>
    /// <param name="host">The host name or address the panel answers on.</param>
    /// <param name="port">The saved port, or <see langword="null"/> for <see cref="DefaultPort"/>.</param>
    /// <param name="useSsl"><see langword="true"/> for HTTPS, <see langword="false"/> for plain HTTP.</param>
    /// <returns>The absolute address.</returns>
    /// <exception cref="ArgumentException"><paramref name="host"/> is empty or is not a valid host name or address.</exception>
    public static Uri ApiUri(string host, int? port, bool useSsl)
    {
        return Build(host, port, useSsl, ApiPath);
    }

    /// <summary>Builds the address of the panel's login page: a plain address that carries no session or token.</summary>
    /// <param name="host">The host name or address the panel answers on.</param>
    /// <param name="port">The saved port, or <see langword="null"/> for <see cref="DefaultPort"/>.</param>
    /// <param name="useSsl"><see langword="true"/> for HTTPS, <see langword="false"/> for plain HTTP.</param>
    /// <returns>The absolute address.</returns>
    /// <exception cref="ArgumentException"><paramref name="host"/> is empty or is not a valid host name or address.</exception>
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
    /// <exception cref="ArgumentException"><paramref name="host"/> is empty or is not a valid host name or address.</exception>
    private static Uri Build(string host, int? port, bool useSsl, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            throw new ArgumentException("The server host is not a valid host name or address.", nameof(host));
        }

        if (port is < 1 or > MaxPort)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "The server port is outside 1 to 65535.");
        }

        return new UriBuilder(useSsl ? Uri.UriSchemeHttps : Uri.UriSchemeHttp, host, port ?? DefaultPort, path).Uri;
    }
}
