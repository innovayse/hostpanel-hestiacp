using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Application;

/// <summary>
/// Turns the return code of a refused command into the reason the host understands. The same code means different
/// things
/// for different commands (<see cref="HestiaCpReturnCode.InvalidObject"/> is a bad user name when a user is created and
/// a
/// bad password when one is changed), so each kind of command has its own method; what every command shares is in
/// <see cref="Shared"/>. The panel's own text is never part of the answer.
/// </summary>
internal static class HestiaCpRefusals
{
    /// <summary>
    /// Maps the refusal of <c>v-add-user</c>: a bad user name, an unknown package (the panel answers it as a missing
    /// object), or a rejected password.
    /// </summary>
    /// <param name="code">The return code.</param>
    /// <returns>The reason.</returns>
    public static PanelRefusalReason ForNewUser(HestiaCpReturnCode code)
    {
        return Shared(code) ?? code switch
        {
            HestiaCpReturnCode.InvalidObject or HestiaCpReturnCode.InvalidArguments
                => PanelRefusalReason.UsernameInvalid,
            HestiaCpReturnCode.NotExist => PanelRefusalReason.PackageUnknown,
            HestiaCpReturnCode.Password => PanelRefusalReason.PasswordRejected,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>Maps the refusal of <c>v-add-domain</c>.</summary>
    /// <param name="code">The return code.</param>
    /// <returns>The reason.</returns>
    public static PanelRefusalReason ForDomain(HestiaCpReturnCode code)
    {
        return Shared(code) ?? code switch
        {
            HestiaCpReturnCode.InvalidObject or HestiaCpReturnCode.InvalidArguments or HestiaCpReturnCode.Exists
                => PanelRefusalReason.DomainInvalid,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>Maps the refusal of <c>v-change-user-password</c>.</summary>
    /// <param name="code">The return code.</param>
    /// <returns>The reason.</returns>
    public static PanelRefusalReason ForPassword(HestiaCpReturnCode code)
    {
        return Shared(code) ?? code switch
        {
            HestiaCpReturnCode.InvalidObject or HestiaCpReturnCode.InvalidArguments or HestiaCpReturnCode.Password
                => PanelRefusalReason.PasswordRejected,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>Maps the refusal of <c>v-change-user-package</c>.</summary>
    /// <param name="code">The return code.</param>
    /// <returns>The reason.</returns>
    public static PanelRefusalReason ForPackage(HestiaCpReturnCode code)
    {
        return Shared(code) ?? code switch
        {
            HestiaCpReturnCode.InvalidObject or HestiaCpReturnCode.InvalidArguments or HestiaCpReturnCode.NotExist
                => PanelRefusalReason.PackageUnknown,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>Maps the refusal of any other command, which has nothing of its own to refuse over.</summary>
    /// <param name="code">The return code.</param>
    /// <returns>The reason.</returns>
    public static PanelRefusalReason ForOther(HestiaCpReturnCode code)
    {
        return Shared(code) ?? PanelRefusalReason.Other;
    }

    /// <summary>
    /// Maps what every command refuses for alike: a key that is valid but not allowed to do it, and a limit. A key the
    /// panel
    /// does not accept at all never gets here, because the client raises it.
    /// </summary>
    /// <param name="code">The return code.</param>
    /// <returns>The reason, or <see langword="null"/> when the code means something command specific.</returns>
    private static PanelRefusalReason? Shared(HestiaCpReturnCode code)
    {
        return code switch
        {
            HestiaCpReturnCode.Forbidden => PanelRefusalReason.AccessDenied,
            HestiaCpReturnCode.LimitReached or HestiaCpReturnCode.DiskFull => PanelRefusalReason.LimitReached,
            _ => null,
        };
    }
}
