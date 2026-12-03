using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Application.Interfaces;

/// <summary>
/// The commands the plugin runs on a HestiaCP server. Every call names the server it is for and carries no state
/// between calls. A command the panel refuses for an input or a state is a <see cref="HestiaCpReturnCode"/> (see
/// <see cref="HestiaCpReturnCodes.IsOutcome"/>), never an exception; an exception means the outcome is unknown (the
/// panel could not be reached, was busy or broken, or did not answer as HestiaCP) or the host saved a server setting
/// the panel does not accept (a missing or rejected key, a disabled API).
/// </summary>
public interface IHestiaCpApi
{
    /// <summary>Creates a user (<c>v-add-user</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user name of the new account.</param>
    /// <param name="password">The initial password. Secret.</param>
    /// <param name="email">The contact e-mail address.</param>
    /// <param name="package">The name of the package to create the user on.</param>
    /// <param name="displayName">
    /// The client's name for the panel's contact field, or <see langword="null"/> to send none.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> AddUserAsync(
        PanelServerConnection server,
        string userName,
        string password,
        string email,
        string package,
        string? displayName,
        CancellationToken ct);

    /// <summary>
    /// Adds a domain to a user with <c>v-add-domain</c>, which adds the web domain and, on a server that runs the
    /// service and for a package that allows it, the DNS zone and the mail domain of the same name. The plugin sends no
    /// separate command for either.
    /// </summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The owner of the domain.</param>
    /// <param name="domain">The domain name.</param>
    /// <param name="ipAddress">The server address to host the domain on, or <see langword="null"/> for the user's default.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> AddWebDomainAsync(
        PanelServerConnection server, string userName, string domain, string? ipAddress, CancellationToken ct);

    /// <summary>Suspends a user (<c>v-suspend-user</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user to suspend.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> SuspendUserAsync(PanelServerConnection server, string userName, CancellationToken ct);

    /// <summary>Re-activates a user (<c>v-unsuspend-user</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user to re-activate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> UnsuspendUserAsync(PanelServerConnection server, string userName, CancellationToken ct);

    /// <summary>Deletes a user and its data (<c>v-delete-user</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user to delete.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> DeleteUserAsync(PanelServerConnection server, string userName, CancellationToken ct);

    /// <summary>Moves a user to another package (<c>v-change-user-package</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user to move.</param>
    /// <param name="package">The name of the new package.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> ChangePackageAsync(
        PanelServerConnection server, string userName, string package, CancellationToken ct);

    /// <summary>Sets the password of a user (<c>v-change-user-password</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user whose password changes.</param>
    /// <param name="password">The new password. Secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> ChangePasswordAsync(
        PanelServerConnection server, string userName, string password, CancellationToken ct);

    /// <summary>Reads one user (<c>v-list-user</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The user, or the return code that says why there is none
    /// (<see cref="HestiaCpReturnCode.NotExist"/> for an unknown user).
    /// </returns>
    Task<HestiaCpReply<HestiaCpUser>> GetUserAsync(PanelServerConnection server, string userName, CancellationToken ct);

    /// <summary>Reads every user of the server (<c>v-list-users</c>), administrators included.</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The users, or the return code that says why there are none.</returns>
    Task<HestiaCpReply<IReadOnlyList<HestiaCpUser>>> ListUsersAsync(PanelServerConnection server, CancellationToken ct);

    /// <summary>Reads the web domains of a user (<c>v-list-web-domains</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The owner of the domains.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domain names, or the return code that says why there are none.</returns>
    Task<HestiaCpReply<IReadOnlyList<string>>> ListWebDomainsAsync(
        PanelServerConnection server, string userName, CancellationToken ct);

    /// <summary>Reads the packages the server has, with their limits (<c>v-list-user-packages</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The packages, or the return code that says why there are none.</returns>
    Task<HestiaCpReply<IReadOnlyList<HestiaCpPackage>>> ListPackagesAsync(
        PanelServerConnection server, CancellationToken ct);

    /// <summary>Reads the panel's version (<c>v-list-sys-config</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The version, an empty string when the panel does not say, or the return code that says why there is none.
    /// </returns>
    Task<HestiaCpReply<string>> GetVersionAsync(PanelServerConnection server, CancellationToken ct);

    /// <summary>Reads the IP addresses of the server (<c>v-list-sys-ips</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The addresses, or the return code that says why there are none.</returns>
    Task<HestiaCpReply<IReadOnlyList<HestiaCpSystemIp>>> ListSystemIpsAsync(
        PanelServerConnection server, CancellationToken ct);

    /// <summary>Reads the base names of the system shells a user may have (<c>v-list-sys-shells</c>).</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The shell names, or the return code that says why there are none.</returns>
    Task<HestiaCpReply<IReadOnlyList<string>>> ListShellsAsync(PanelServerConnection server, CancellationToken ct);

    /// <summary>Sets the system shell of a user (<c>v-change-user-shell</c>); the same shell again is not an error.</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The user whose shell changes.</param>
    /// <param name="shell">The base name of the shell, one <see cref="ListShellsAsync"/> returned.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> ChangeUserShellAsync(
        PanelServerConnection server, string userName, string shell, CancellationToken ct);

    /// <summary>
    /// Queues a Let's Encrypt certificate for a web domain (<c>v-schedule-letsencrypt-domain</c>). The panel validates
    /// and issues it later from its own queue, once the domain's DNS points at the server, so the call says nothing
    /// about whether a certificate will be issued.
    /// </summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="userName">The owner of the domain.</param>
    /// <param name="domain">The web domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    Task<HestiaCpReturnCode> ScheduleLetsEncryptAsync(
        PanelServerConnection server, string userName, string domain, CancellationToken ct);
}
