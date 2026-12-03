using System.Net;
using System.Net.Sockets;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>
/// What the host's per product options choose for one HestiaCP account. The names of the options are documented here
/// and nowhere else; a key the plugin does not know is ignored, as the SDK asks. Every option is optional, and an
/// order without options gets what the panel does by default.
/// </summary>
/// <param name="IpAddress">
/// The server address the first domain is added on, or <see langword="null"/> for the user's default address.
/// </param>
/// <param name="Shell">
/// The name of the system shell of the user (for example <c>bash</c> or <c>nologin</c>), or <see langword="null"/> to
/// keep the shell the package sets.
/// </param>
/// <param name="LetsEncrypt">
/// Whether a Let's Encrypt certificate is scheduled for the first domain; <see langword="true"/> unless the product
/// says <c>no</c>.
/// </param>
public sealed record HestiaCpOrderOptions(string? IpAddress, string? Shell, bool LetsEncrypt)
{
    /// <summary>The option key that names the server address of the first domain.</summary>
    public const string IpAddressKey = "ipAddress";

    /// <summary>The option key that names the system shell of the user.</summary>
    public const string ShellKey = "shell";

    /// <summary>The option key that switches the Let's Encrypt certificate on or off.</summary>
    public const string LetsEncryptKey = "letsEncrypt";

    /// <summary>The longest shell name accepted: a base name from the panel's list of shells.</summary>
    private const int MaxShellLength = 32;

    /// <summary>Gets the options of a product that has none.</summary>
    public static HestiaCpOrderOptions Default { get; } = new(null, null, true);

    /// <summary>Reads the options of an order.</summary>
    /// <param name="values">The product options the host sent, or <see langword="null"/> when there are none.</param>
    /// <param name="options">The options; <see cref="Default"/> when a problem is reported.</param>
    /// <returns>
    /// <see cref="HestiaCpOptionProblem.None"/> when every option present is well formed, otherwise the first option
    /// that is not. A malformed option is reported and never repaired or ignored: the operator fixes the product.
    /// </returns>
    public static HestiaCpOptionProblem Read(
        IReadOnlyDictionary<string, string>? values, out HestiaCpOrderOptions options)
    {
        options = Default;
        if (values is null)
        {
            return HestiaCpOptionProblem.None;
        }

        string? ip = null;
        if (values.TryGetValue(IpAddressKey, out var ipText))
        {
            ip = ipText.Trim();
            if (!IsIpv4(ip))
            {
                return HestiaCpOptionProblem.IpAddress;
            }
        }

        string? shell = null;
        if (values.TryGetValue(ShellKey, out var shellText))
        {
            shell = shellText.Trim();
            if (!IsShellName(shell))
            {
                return HestiaCpOptionProblem.Shell;
            }
        }

        var letsEncrypt = true;
        if (values.TryGetValue(LetsEncryptKey, out var letsEncryptText))
        {
            switch (letsEncryptText.Trim().ToLowerInvariant())
            {
                case "yes" or "true":
                    letsEncrypt = true;
                    break;
                case "no" or "false":
                    letsEncrypt = false;
                    break;
                default:
                    return HestiaCpOptionProblem.LetsEncrypt;
            }
        }

        options = new HestiaCpOrderOptions(ip, shell, letsEncrypt);
        return HestiaCpOptionProblem.None;
    }

    /// <summary>Tells whether a value is an IPv4 address in the dotted form the panel reads.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for four decimal parts that survive a round trip unchanged.</returns>
    private static bool IsIpv4(string value)
    {
        return IPAddress.TryParse(value, out var address)
            && address.AddressFamily == AddressFamily.InterNetwork
            && string.Equals(address.ToString(), value, StringComparison.Ordinal);
    }

    /// <summary>Tells whether a value is the base name of a system shell: lower case letters, digits, dash, underscore.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for a name that cannot hold a path or an option.</returns>
    private static bool IsShellName(string value)
    {
        return value.Length is >= 1 and <= MaxShellLength
            && char.IsAsciiLetterLower(value[0])
            && value.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character)
                || character is '-' or '_');
    }
}
