using System.Globalization;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>Reads and classifies the return codes of HestiaCP commands.</summary>
public static class HestiaCpReturnCodes
{
    /// <summary>Reads the body HestiaCP answers when a command is sent with <c>returncode=yes</c>: the return code alone.</summary>
    /// <param name="body">The answer body.</param>
    /// <returns>
    /// The code; <see cref="HestiaCpReturnCode.Unrecognized"/> for a whole number that is not a HestiaCP code; or
    /// <see langword="null"/> when the body is not a whole number, which means the server is not answering as HestiaCP.
    /// </returns>
    public static HestiaCpReturnCode? TryParse(string? body)
    {
        if (!int.TryParse(body?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        var code = (HestiaCpReturnCode)number;
        return number < (int)HestiaCpReturnCode.Unrecognized && Enum.IsDefined(code) ? code : HestiaCpReturnCode.Unrecognized;
    }

    /// <summary>Tells whether a code means the panel does not let the saved key do what it was asked.</summary>
    /// <param name="code">The code.</param>
    /// <returns><see langword="true"/> for a rejected key, a forbidden object or a denied API call.</returns>
    public static bool IsAccessDenied(HestiaCpReturnCode code)
    {
        return code is HestiaCpReturnCode.AccessKeyRejected or HestiaCpReturnCode.Forbidden or HestiaCpReturnCode.ApiAccessDenied;
    }
}
