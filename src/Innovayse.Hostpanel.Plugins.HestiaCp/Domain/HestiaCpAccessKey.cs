using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>
/// The shape of the access key the host saves in the access hash field: <c>ACCESS_KEY_ID:SECRET_KEY</c>. HestiaCP reads
/// a <c>hash</c> as an access key only when it holds exactly one colon and the two parts are 20 and 40 characters long;
/// anything else it takes for the older single hash format, which cannot hold a colon, and answers that the
/// authentication failed. Checking the shape here means a key typed wrongly is reported as such before any request.
/// </summary>
public static class HestiaCpAccessKey
{
    /// <summary>The length of the access key id, the part before the colon.</summary>
    public const int IdLength = 20;

    /// <summary>The length of the secret key, the part after the colon.</summary>
    public const int SecretLength = 40;

    /// <summary>The character that separates the access key id from the secret key.</summary>
    private const char Separator = ':';

    /// <summary>Tells whether a saved key has the shape the panel reads as an access key.</summary>
    /// <param name="value">The saved access hash, which may be <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when it is an id of <see cref="IdLength"/> and a secret of <see cref="SecretLength"/>
    /// characters joined by one colon, with no control character; the content of the two parts is not judged, only the
    /// panel knows the keys it issued.
    /// </returns>
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        if (!HestiaCpArgument.IsSendable(value))
        {
            return false;
        }

        var parts = value.Split(Separator);
        return parts.Length == 2 && parts[0].Length == IdLength && parts[1].Length == SecretLength;
    }
}
