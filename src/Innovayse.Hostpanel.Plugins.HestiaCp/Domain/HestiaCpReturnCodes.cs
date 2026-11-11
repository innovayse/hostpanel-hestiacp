using System.Globalization;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>Reads and classifies the return codes of HestiaCP commands.</summary>
public static class HestiaCpReturnCodes
{
    /// <summary>
    /// Reads the body HestiaCP answers when a command is sent with <c>returncode=yes</c>: the return code alone.
    /// </summary>
    /// <param name="body">The answer body.</param>
    /// <returns>
    /// The code together with the number as printed, so a message can name the real number; the code is
    /// <see cref="HestiaCpReturnCode.Unrecognized"/> for a whole number that is not a HestiaCP code. It is
    /// <see langword="null"/> when the body is not a whole number that fits in 32 bits (at most ten digits), which
    /// means the server is not answering as HestiaCP.
    /// </returns>
    public static (HestiaCpReturnCode Code, int Number)? TryParse(string? body)
    {
        if (!int.TryParse(body?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        var isDocumented = number < (int)HestiaCpReturnCode.Unrecognized && Enum.IsDefined((HestiaCpReturnCode)number);
        return (isDocumented ? (HestiaCpReturnCode)number : HestiaCpReturnCode.Unrecognized, number);
    }

    /// <summary>
    /// Tells whether a code is an outcome of the command itself, which the plugin answers to the host: success,
    /// an object that is missing, present or already in the wanted state, an input the panel refuses, a limit,
    /// or a key without the permission. Every other code (a busy or broken server, a disabled subsystem, a
    /// disabled or refused API, an object in use, a number nobody documents) says nothing about the account and
    /// is raised, so the host retries.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns><see langword="true"/> for an outcome the plugin reports.</returns>
    public static bool IsOutcome(HestiaCpReturnCode code)
    {
        return code is HestiaCpReturnCode.Ok
            or HestiaCpReturnCode.InvalidArguments
            or HestiaCpReturnCode.InvalidObject
            or HestiaCpReturnCode.NotExist
            or HestiaCpReturnCode.Exists
            or HestiaCpReturnCode.Suspended
            or HestiaCpReturnCode.Unsuspended
            or HestiaCpReturnCode.LimitReached
            or HestiaCpReturnCode.Password
            or HestiaCpReturnCode.Forbidden
            or HestiaCpReturnCode.DiskFull;
    }

    /// <summary>
    /// Tells whether a code means the host's configuration of the server is wrong: the API is disabled on the panel, or
    /// the panel refuses this address or key.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns><see langword="true"/> for a disabled API or a refused call.</returns>
    public static bool IsAccessRejected(HestiaCpReturnCode code)
    {
        return code is HestiaCpReturnCode.ApiDisabled or HestiaCpReturnCode.ApiAccessDenied;
    }
}
