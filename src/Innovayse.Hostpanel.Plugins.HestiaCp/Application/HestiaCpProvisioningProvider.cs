using System.Diagnostics.CodeAnalysis;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Application;

/// <summary>
/// The HestiaCP control panel as a Hostpanel provisioning plugin. A hosting account is a HestiaCP user with one domain
/// (added with <c>v-add-domain</c>), and the user name is the account reference the host stores. One instance serves
/// every HestiaCP server: the server and its access key arrive in each call, and nothing is kept between calls.
/// </summary>
/// <remarks>
/// <para>
/// <c>v-add-domain</c> adds three things under the one name: the web domain, the DNS zone and the mail domain. The panel
/// adds each of them only when the server runs that service (web, DNS, mail) and the package still has room for it, and
/// refuses the command only when it could add none of them. The plugin sends no separate <c>v-add-dns-domain</c> or
/// <c>v-add-mail-domain</c>: it would repeat what the one command already does. The domain is then queued for a
/// Let's Encrypt certificate with <c>v-schedule-letsencrypt-domain</c>; the panel issues it from its own queue once the
/// domain's DNS reaches the server, so a domain that does not resolve yet does not use up the certificate authority's
/// failed validation limit. The product options <see cref="HestiaCpOrderOptions.IpAddressKey"/>,
/// <see cref="HestiaCpOrderOptions.ShellKey"/> and <see cref="HestiaCpOrderOptions.LetsEncryptKey"/> choose the server
/// address of the domain, the shell of the user and whether the certificate is queued.
/// </para>
/// <para>
/// Every operation honours the idempotency promises of <see cref="IProvisioningPanelPlugin"/>: a refusal that means the
/// wanted state is already reached (the user exists, is suspended, is gone) is answered from what the panel then holds.
/// HestiaCP has no command that issues a sign-in link, so single sign on is answered as not supported, never faked. A
/// panel failure that says nothing about the account (busy, broken, a disabled API, a rejected key) is thrown, so the
/// host retries, and is never turned into a refusal. HestiaCP has no resellers, only users and administrators, so a
/// reseller create is refused and never made into a user.
/// </para>
/// <para>
/// The status page of a plugin (<c>IPluginStatus</c>) is not implemented: it is asked without a server, and a panel can
/// only be reached with one. The connection test of each server (<see cref="TestConnectionAsync"/>) is what shows the
/// state of a panel.
/// </para>
/// </remarks>
public sealed class HestiaCpProvisioningProvider : ProvisioningProviderBase,
    IProvisioningPanelLoginPlugin,
    IProvisioningPanelPackagesPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "hestiacp";

    /// <summary>The commands the plugin runs on the panel.</summary>
    private readonly IHestiaCpApi _api;

    /// <summary>The clock the usage read time comes from.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the plugin; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">The configuration the host composed for this plugin; no server data in it.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches a panel.</param>
    /// <exception cref="ArgumentNullException">A dependency is <see langword="null"/>.</exception>
    public HestiaCpProvisioningProvider(
        IConfiguration configuration, ILogger<HestiaCpProvisioningProvider> logger, IPanelTransport transport)
        : this(configuration, logger, transport, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the plugin with an explicit clock. Internal on purpose, so the activator only ever sees
    /// the public constructor (a bare clock is not something the host registers for plugins).
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin; no server data in it.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches a panel.</param>
    /// <param name="time">The clock the usage read time comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is <see langword="null"/>.</exception>
    internal HestiaCpProvisioningProvider(
        IConfiguration configuration,
        ILogger<HestiaCpProvisioningProvider> logger,
        IPanelTransport transport,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(time);
        _api = new HestiaCpApiClient(transport, time);
        _time = time;
    }

    /// <inheritdoc/>
    public async Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        var server = context.Server;
        if (context.Level == PanelAccountLevel.Reseller)
        {
            // The panel has no reseller role, and a plain user made in its place would give the client less than was
            // sold.
            Logger.LogWarning(
                "Create refused for service {ServiceId} on server {ServerId}: HestiaCP has no reseller accounts",
                context.Service.ServiceId,
                server.ServerId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        var email = context.Client.Email;
        if (string.IsNullOrWhiteSpace(email))
        {
            // HestiaCP cannot create a user without a contact address, and inventing one would put a made-up address on
            // a real account.
            Logger.LogWarning(
                "Create refused for service {ServiceId} on server {ServerId}: the client has no e-mail address",
                context.Service.ServiceId,
                server.ServerId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        // What the panel would misread is answered here, before any request, with the reason that fits the input.
        if (InputRefusal(context, email) is { } invalid)
        {
            Logger.LogWarning(
                "Create refused for service {ServiceId} on server {ServerId}: an input is not acceptable ({Reason})",
                context.Service.ServiceId,
                server.ServerId,
                invalid);
            return PanelCreateResult.Refused(invalid);
        }

        var problem = HestiaCpOrderOptions.Read(context.ProductOptions, out var options);
        if (problem != HestiaCpOptionProblem.None)
        {
            Logger.LogWarning(
                "Create refused for service {ServiceId} on server {ServerId}: a product option is not acceptable ({Problem})",
                context.Service.ServiceId,
                server.ServerId,
                problem);
            return PanelCreateResult.Refused(
                problem == HestiaCpOptionProblem.IpAddress ? PanelRefusalReason.AddressInvalid : PanelRefusalReason.Other);
        }

        // What the options name is checked against the panel before the first write, so a refusal leaves nothing behind.
        if (await OptionRefusalAsync(context, options, ct) is { } unusable)
        {
            return PanelCreateResult.Refused(unusable);
        }

        var loginUrl = HestiaCpAddress.LoginUrl(server);

        // The package is not read first: a retry must not be refused because the package left the list after the user
        // was made. The panel answers an unknown package itself.
        var added = await _api.AddUserAsync(
            server, context.Username, context.Password, email, context.Package.Name, context.Client.Name, ct);
        if (added == HestiaCpReturnCode.Exists)
        {
            return await ExistingAccountAsync(context, options, loginUrl, ct);
        }

        if (added != HestiaCpReturnCode.Ok)
        {
            return PanelCreateResult.Refused(
                Refusal(
                    nameof(CreateAccountAsync), server, context.Service, added, HestiaCpRefusals.ForNewUser(added)));
        }

        var domain = await _api.AddWebDomainAsync(
            server, context.Username, context.DomainName, options.IpAddress, ct);
        if (domain != HestiaCpReturnCode.Ok)
        {
            // The user was created by this very call, so it is removed again: a refused domain must not leave a half
            // account that the next attempt would take for finished.
            await RollBackNewUserAsync(context, ct);
            return PanelCreateResult.Refused(
                Refusal(
                    nameof(CreateAccountAsync), server, context.Service, domain, HestiaCpRefusals.ForDomain(domain)));
        }

        if (options.Shell is { } shell)
        {
            var shellCode = await _api.ChangeUserShellAsync(server, context.Username, shell, ct);
            if (shellCode != HestiaCpReturnCode.Ok)
            {
                // The sold shell could not be set, so the account is not what was ordered: it is removed again, as
                // for a refused domain, and the next attempt starts clean.
                await RollBackNewUserAsync(context, ct);
                return PanelCreateResult.Refused(
                    Refusal(
                        nameof(CreateAccountAsync),
                        server,
                        context.Service,
                        shellCode,
                        HestiaCpRefusals.ForOther(shellCode)));
            }
        }

        await ScheduleCertificateAsync(context, options, ct);
        return PanelCreateResult.Created(context.Username, loginUrl);
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> SuspendAccountAsync(PanelSuspendContext context, CancellationToken ct)
    {
        if (!TryReference(context.Service, out var userName))
        {
            return PanelActionResult.NotFound();
        }

        var code = await _api.SuspendUserAsync(context.Server, userName, ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.Suspended:
                return PanelActionResult.AlreadyDone();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.NotFound();
            default:
                return PanelActionResult.Refused(
                    Refusal(
                        nameof(SuspendAccountAsync),
                        context.Server,
                        context.Service,
                        code,
                        HestiaCpRefusals.ForOther(code)));
        }
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> UnsuspendAccountAsync(PanelAccountContext context, CancellationToken ct)
    {
        if (!TryReference(context.Service, out var userName))
        {
            return PanelActionResult.NotFound();
        }

        var code = await _api.UnsuspendUserAsync(context.Server, userName, ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.Unsuspended:
                return PanelActionResult.AlreadyDone();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.NotFound();
            default:
                return PanelActionResult.Refused(
                    Refusal(
                        nameof(UnsuspendAccountAsync),
                        context.Server,
                        context.Service,
                        code,
                        HestiaCpRefusals.ForOther(code)));
        }
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> TerminateAccountAsync(PanelTerminateContext context, CancellationToken ct)
    {
        if (!TryReference(context.Service, out var userName))
        {
            // A reference the panel cannot hold names no account, and an account that is not there is already gone.
            return PanelActionResult.AlreadyDone();
        }

        var code = await _api.DeleteUserAsync(context.Server, userName, ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.AlreadyDone();
            default:
                // A refusal over an account that is already gone still reaches the wanted state; only a refusal over a
                // live account is one.
                var lookup = await _api.GetUserAsync(context.Server, userName, ct);
                return lookup.Code == HestiaCpReturnCode.NotExist
                    ? PanelActionResult.AlreadyDone()
                    : PanelActionResult.Refused(
                        Refusal(
                            nameof(TerminateAccountAsync),
                            context.Server,
                            context.Service,
                            code,
                            HestiaCpRefusals.ForOther(code)));
        }
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        if (!TryReference(context.Service, out var userName))
        {
            return PanelActionResult.NotFound();
        }

        var package = context.Package.Name;
        if (!HestiaCpArgument.IsSendable(package))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var problem = HestiaCpOrderOptions.Read(context.ProductOptions, out var options);
        if (problem != HestiaCpOptionProblem.None)
        {
            Logger.LogWarning(
                "Package change for service {ServiceId} on server {ServerId} refused: a product option is not acceptable ({Problem})",
                context.Service.ServiceId,
                context.Server.ServerId,
                problem);
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var user = await _api.GetUserAsync(context.Server, userName, ct);
        if (!user.TryGet(out var current))
        {
            return user.Code == HestiaCpReturnCode.NotExist
                ? PanelActionResult.NotFound()
                : PanelActionResult.Refused(
                    Refusal(
                        nameof(ChangePackageAsync),
                        context.Server,
                        context.Service,
                        user.Code,
                        HestiaCpRefusals.ForOther(user.Code)));
        }

        // Answered before the package list is read: an account already on the package stays done even when the list no
        // longer holds it. The shell of the product is part of the wanted state; the address and the certificate
        // options belong to a create and are not applied to a domain that exists.
        var packageDone = string.Equals(current.Package, package, StringComparison.Ordinal);
        var wantedShell = string.Equals(current.Shell, options.Shell, StringComparison.Ordinal) ? null : options.Shell;
        if (packageDone && wantedShell is null)
        {
            return PanelActionResult.AlreadyDone();
        }

        if (wantedShell is not null && await ShellRefusalAsync(
            nameof(ChangePackageAsync), context.Server, context.Service, wantedShell, ct) is { } unlisted)
        {
            return PanelActionResult.Refused(unlisted);
        }

        if (!packageDone && await PackageRefusalAsync(context, userName, package, ct) is { } refused)
        {
            return PanelActionResult.Refused(refused);
        }

        if (wantedShell is not null)
        {
            var shellCode = await _api.ChangeUserShellAsync(context.Server, userName, wantedShell, ct);
            if (shellCode != HestiaCpReturnCode.Ok)
            {
                return PanelActionResult.Refused(
                    Refusal(
                        nameof(ChangePackageAsync),
                        context.Server,
                        context.Service,
                        shellCode,
                        HestiaCpRefusals.ForOther(shellCode)));
            }
        }

        return PanelActionResult.Done();
    }

    /// <summary>Moves a user to a package the panel lists.</summary>
    /// <param name="context">The package change.</param>
    /// <param name="userName">The user to move.</param>
    /// <param name="package">The wanted package.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reason to refuse with, or <see langword="null"/> when the user is on the package.</returns>
    private async Task<PanelRefusalReason?> PackageRefusalAsync(
        PanelChangePackageContext context, string userName, string package, CancellationToken ct)
    {
        var packages = await _api.ListPackagesAsync(context.Server, ct);
        if (!packages.TryGet(out var knownPackages))
        {
            return Refusal(
                nameof(ChangePackageAsync),
                context.Server,
                context.Service,
                packages.Code,
                HestiaCpRefusals.ForOther(packages.Code));
        }

        if (!knownPackages.Any(candidate => string.Equals(candidate.Name, package, StringComparison.Ordinal)))
        {
            return PanelRefusalReason.PackageUnknown;
        }

        var code = await _api.ChangePackageAsync(context.Server, userName, package, ct);
        return code == HestiaCpReturnCode.Ok
            ? null
            : Refusal(
                nameof(ChangePackageAsync), context.Server, context.Service, code, HestiaCpRefusals.ForPackage(code));
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        if (!TryReference(context.Service, out var userName))
        {
            return PanelActionResult.NotFound();
        }

        if (!HestiaCpArgument.IsSendable(context.NewPassword))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PasswordRejected);
        }

        var code = await _api.ChangePasswordAsync(context.Server, userName, context.NewPassword, ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.NotFound();
            default:
                return PanelActionResult.Refused(
                    Refusal(
                        nameof(ChangePasswordAsync),
                        context.Server,
                        context.Service,
                        code,
                        HestiaCpRefusals.ForPassword(code)));
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// HestiaCP offers no API command that signs a user in; its "login as user" works only inside an
    /// administrator's own browser session.
    /// </remarks>
    public Task<PanelSsoResult> CreateSsoLinkAsync(PanelSsoContext context, CancellationToken ct)
    {
        return Task.FromResult(PanelSsoResult.NotSupported());
    }

    /// <inheritdoc/>
    public async Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        if (!TryReference(context.Service, out var userName))
        {
            return PanelUsageResult.NotFound();
        }

        var user = await _api.GetUserAsync(context.Server, userName, ct);
        if (user.TryGet(out var found))
        {
            return PanelUsageResult.Read(HestiaCpAccountMapper.ToUsage(found, _time.GetUtcNow()));
        }

        return user.Code == HestiaCpReturnCode.NotExist
            ? PanelUsageResult.NotFound()
            : PanelUsageResult.Refused(
                Refusal(
                    nameof(GetUsageAsync),
                    context.Server,
                    context.Service,
                    user.Code,
                    HestiaCpRefusals.ForOther(user.Code)));
    }

    /// <inheritdoc/>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(
        PanelTestConnectionContext context, CancellationToken ct)
    {
        var server = context.Server;
        if (string.IsNullOrWhiteSpace(server.AccessHash))
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var users = await _api.ListUsersAsync(server, ct);
            if (!users.TryGet(out var accounts))
            {
                Logger.LogWarning(
                    "Connection test of server {ServerId} answered {ReturnCode}", server.ServerId, users.Code);
                return PanelConnectionTestResult.Failed(ConnectionOutcome(users.Code));
            }

            var version = await _api.GetVersionAsync(server, ct);
            if (!version.TryGet(out var versionText))
            {
                Logger.LogWarning(
                    "Connection test of server {ServerId} answered {ReturnCode} reading the version",
                    server.ServerId,
                    version.Code);
                return PanelConnectionTestResult.Failed(ConnectionOutcome(version.Code));
            }

            return PanelConnectionTestResult.Connected(
                string.IsNullOrEmpty(versionText) ? null : versionText,
                accounts.Count(user => !user.IsAdministrator));
        }
        catch (HestiaCpAccessRejectedException exception)
        {
            // The panel does not accept the saved key: that is a failed authentication, whatever the status or code
            // that said so.
            Logger.LogWarning(
                "Connection test of server {ServerId} was refused: {Reason}", server.ServerId, exception.Message);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // The test exists to answer "can the host reach the panel": a refused address, a timeout or a foreign
            // answer is that answer.
            Logger.LogWarning(
                exception, "Connection test of server {ServerId} could not reach the panel", server.ServerId);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <c>v-list-users</c> prints every user in one answer and takes no offset or key to start after, so the listing is
    /// always one page and <see cref="PanelAccountListResult.NextCursor"/> is always <see langword="null"/>, whatever the
    /// cursor of the call: a cursor added here would have nothing to cut on. Administrators are not hosting accounts
    /// and are left out. HestiaCP has no resellers, so a listing of the reseller level is an empty page without a
    /// request.
    /// </remarks>
    public async Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        if (context.Level == PanelAccountLevel.Reseller)
        {
            return PanelAccountListResult.Page([], null);
        }

        var users = await _api.ListUsersAsync(context.Server, ct);
        if (!users.TryGet(out var found))
        {
            Logger.LogWarning(
                "Listing accounts of server {ServerId} answered {ReturnCode}", context.Server.ServerId, users.Code);
            return PanelAccountListResult.Refused(HestiaCpRefusals.ForOther(users.Code));
        }

        var loginUrl = HestiaCpAddress.LoginUrl(context.Server);
        var accounts = found
            .Where(user => !user.IsAdministrator)
            .OrderBy(user => user.Name, StringComparer.Ordinal)
            .Select(user => HestiaCpAccountMapper.ToAccount(user, loginUrl))
            .ToList();
        return PanelAccountListResult.Page(accounts, null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The details are the user name, the first domain of the account, the server's address and the address of the
    /// panel's login page. HestiaCP never reveals a password, so none is returned. The domain list also tells whether
    /// the account exists: <c>v-list-web-domains</c> answers "not exist" for an unknown user.
    /// </remarks>
    public async Task<ValueResult<PanelLoginDetails, PanelRefusalReason>> GetLoginDetailsAsync(
        PanelAccountContext context, CancellationToken ct)
    {
        if (!TryReference(context.Service, out var userName))
        {
            return ValueResult<PanelLoginDetails, PanelRefusalReason>.NotFound();
        }

        var domains = await _api.ListWebDomainsAsync(context.Server, userName, ct);
        if (!domains.TryGet(out var names))
        {
            return domains.Code == HestiaCpReturnCode.NotExist
                ? ValueResult<PanelLoginDetails, PanelRefusalReason>.NotFound()
                : ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(
                    Refusal(
                        nameof(GetLoginDetailsAsync),
                        context.Server,
                        context.Service,
                        domains.Code,
                        HestiaCpRefusals.ForOther(domains.Code)));
        }

        var server = context.Server;
        return ValueResult<PanelLoginDetails, PanelRefusalReason>.Done(
            new PanelLoginDetails(
                userName,
                null,
                names.FirstOrDefault(),
                server.IpAddress,
                HestiaCpAddress.LoginUrl(server)));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <c>v-list-user-packages</c> prints every package with its limits in one answer. A limit the panel prints as
    /// unlimited is no limit, and the inode quota is always empty because HestiaCP has none.
    /// </remarks>
    public async Task<ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>> ListPackagesAsync(
        PanelListPackagesContext context, CancellationToken ct)
    {
        var packages = await _api.ListPackagesAsync(context.Server, ct);
        if (!packages.TryGet(out var found))
        {
            Logger.LogWarning(
                "Listing packages of server {ServerId} answered {ReturnCode}", context.Server.ServerId, packages.Code);
            return ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Refused(
                HestiaCpRefusals.ForOther(packages.Code));
        }

        IReadOnlyList<PanelPackageDetails> details = found
            .OrderBy(package => package.Name, StringComparer.Ordinal)
            .Select(HestiaCpAccountMapper.ToPackageDetails)
            .ToList();
        return ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Done(details);
    }

    /// <summary>
    /// Answers a create for a user name the panel already holds: reads the account and completes it when an earlier
    /// attempt stopped before the domain.
    /// </summary>
    /// <remarks>
    /// The host chooses the user name and passes the same one on every attempt of a service, so a user with that
    /// name is taken to be this account; the plugin does not compare owners, because the panel keeps none
    /// besides the e-mail address.
    /// </remarks>
    /// <param name="context">The create being repeated.</param>
    /// <param name="options">The product options of the order.</param>
    /// <param name="loginUrl">The address of the panel's login page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The existing account, or a refusal when it cannot be read or completed.</returns>
    private async Task<PanelCreateResult> ExistingAccountAsync(
        PanelCreateAccountContext context, HestiaCpOrderOptions options, string loginUrl, CancellationToken ct)
    {
        var domains = await _api.ListWebDomainsAsync(context.Server, context.Username, ct);
        if (!domains.TryGet(out var names))
        {
            return PanelCreateResult.Refused(
                Refusal(
                    nameof(CreateAccountAsync),
                    context.Server,
                    context.Service,
                    domains.Code,
                    HestiaCpRefusals.ForOther(domains.Code)));
        }

        var existing = names.FirstOrDefault();
        var domainAdded = false;
        if (existing is null)
        {
            var added = await _api.AddWebDomainAsync(
                context.Server, context.Username, context.DomainName, options.IpAddress, ct);
            if (added != HestiaCpReturnCode.Ok)
            {
                return PanelCreateResult.Refused(
                    Refusal(
                        nameof(CreateAccountAsync),
                        context.Server,
                        context.Service,
                        added,
                        HestiaCpRefusals.ForDomain(added)));
            }

            existing = context.DomainName;
            domainAdded = true;
        }

        // The shell is set again on every repeat: the command is idempotent, and an earlier attempt may have stopped
        // before it. The account already existed, so a refusal here leaves it as it is.
        if (options.Shell is { } shell)
        {
            var shellCode = await _api.ChangeUserShellAsync(context.Server, context.Username, shell, ct);
            if (shellCode != HestiaCpReturnCode.Ok)
            {
                return PanelCreateResult.Refused(
                    Refusal(
                        nameof(CreateAccountAsync),
                        context.Server,
                        context.Service,
                        shellCode,
                        HestiaCpRefusals.ForOther(shellCode)));
            }
        }

        if (domainAdded)
        {
            await ScheduleCertificateAsync(context, options, ct);
        }

        return PanelCreateResult.AlreadyExists(context.Username, existing, loginUrl);
    }

    /// <summary>
    /// Checks what the product options of a create name against the panel: the server address must be one the panel
    /// lets this user host on, and the shell one the panel lists. Nothing is read for an option that is absent.
    /// </summary>
    /// <param name="context">The create.</param>
    /// <param name="options">The options of the order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reason to refuse with, or <see langword="null"/> when the options can be applied.</returns>
    private async Task<PanelRefusalReason?> OptionRefusalAsync(
        PanelCreateAccountContext context, HestiaCpOrderOptions options, CancellationToken ct)
    {
        if (options.IpAddress is { } address)
        {
            var addresses = await _api.ListSystemIpsAsync(context.Server, ct);
            if (!addresses.TryGet(out var known))
            {
                return Refusal(
                    nameof(CreateAccountAsync),
                    context.Server,
                    context.Service,
                    addresses.Code,
                    HestiaCpRefusals.ForOther(addresses.Code));
            }

            var match = known.FirstOrDefault(candidate => candidate.Matches(address));
            if (match is null)
            {
                return RefusedOption(context, HestiaCpOptionProblem.IpAddress, PanelRefusalReason.AddressInvalid);
            }

            if (!match.IsUsableBy(context.Username))
            {
                return RefusedOption(context, HestiaCpOptionProblem.IpAddress, PanelRefusalReason.AddressTaken);
            }
        }

        return options.Shell is { } shell
            ? await ShellRefusalAsync(nameof(CreateAccountAsync), context.Server, context.Service, shell, ct)
            : null;
    }

    /// <summary>Checks that a shell is one the panel lists.</summary>
    /// <param name="operation">The operation that asks for the shell.</param>
    /// <param name="server">The server to ask.</param>
    /// <param name="service">The service the shell is for.</param>
    /// <param name="shell">The base name of the shell.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reason to refuse with, or <see langword="null"/> when the shell is listed.</returns>
    private async Task<PanelRefusalReason?> ShellRefusalAsync(
        string operation, PanelServerConnection server, PanelService service, string shell, CancellationToken ct)
    {
        var shells = await _api.ListShellsAsync(server, ct);
        if (!shells.TryGet(out var known))
        {
            return Refusal(operation, server, service, shells.Code, HestiaCpRefusals.ForOther(shells.Code));
        }

        if (known.Contains(shell, StringComparer.Ordinal))
        {
            return null;
        }

        Logger.LogWarning(
            "Service {ServiceId} on server {ServerId} asks for a shell the panel does not list ({Problem})",
            service.ServiceId,
            server.ServerId,
            HestiaCpOptionProblem.Shell);
        return PanelRefusalReason.Other;
    }

    /// <summary>Records that an option names something the panel cannot use and hands the reason back.</summary>
    /// <param name="context">The create.</param>
    /// <param name="problem">The option that is refused.</param>
    /// <param name="reason">The reason to hand to the host.</param>
    /// <returns><paramref name="reason"/>, unchanged.</returns>
    private PanelRefusalReason RefusedOption(
        PanelCreateAccountContext context, HestiaCpOptionProblem problem, PanelRefusalReason reason)
    {
        Logger.LogWarning(
            "Create refused for service {ServiceId} on server {ServerId}: the panel cannot use an option ({Problem})",
            context.Service.ServiceId,
            context.Server.ServerId,
            problem);
        return reason;
    }

    /// <summary>
    /// Removes the user this create made, so a create that could not finish leaves nothing the next attempt would take
    /// for a finished account.
    /// </summary>
    /// <param name="context">The create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the user is gone.</returns>
    /// <exception cref="InvalidOperationException">
    /// The panel did not confirm the removal, so the state of the account is unknown and the host must retry.
    /// </exception>
    private async Task RollBackNewUserAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        var removed = await _api.DeleteUserAsync(context.Server, context.Username, ct);
        if (removed is HestiaCpReturnCode.Ok or HestiaCpReturnCode.NotExist)
        {
            return;
        }

        Logger.LogError(
            "Rolling back the user of service {ServiceId} on server {ServerId} answered {ReturnCode}",
            context.Service.ServiceId,
            context.Server.ServerId,
            removed);
        throw new InvalidOperationException(
            "The account could not be rolled back after the create was refused, so its state is unknown.");
    }

    /// <summary>
    /// Queues the Let's Encrypt certificate of the new domain. The account is already what was sold, so a certificate
    /// that cannot be queued (the panel has no SSL support, or the queue is busy) is logged and does not fail the create.
    /// </summary>
    /// <param name="context">The create.</param>
    /// <param name="options">The options of the order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the certificate is queued or the attempt is recorded.</returns>
    private async Task ScheduleCertificateAsync(
        PanelCreateAccountContext context, HestiaCpOrderOptions options, CancellationToken ct)
    {
        if (!options.LetsEncrypt)
        {
            return;
        }

        try
        {
            var code = await _api.ScheduleLetsEncryptAsync(context.Server, context.Username, context.DomainName, ct);
            if (code != HestiaCpReturnCode.Ok)
            {
                Logger.LogWarning(
                    "The certificate of service {ServiceId} on server {ServerId} was not queued: {ReturnCode}",
                    context.Service.ServiceId,
                    context.Server.ServerId,
                    code);
            }
        }
        catch (HestiaCpProtocolException exception)
        {
            Logger.LogWarning(
                exception,
                "The certificate of service {ServiceId} on server {ServerId} was not queued",
                context.Service.ServiceId,
                context.Server.ServerId);
        }
    }

    /// <summary>
    /// Checks the inputs of a create that the panel would misread, each against the reason that fits it.
    /// </summary>
    /// <param name="context">The create.</param>
    /// <param name="email">The contact address, already known to be present.</param>
    /// <returns>The reason to refuse with, or <see langword="null"/> when every input can be sent.</returns>
    private static PanelRefusalReason? InputRefusal(PanelCreateAccountContext context, string email)
    {
        if (!HestiaCpArgument.IsSendable(context.Username))
        {
            return PanelRefusalReason.UsernameInvalid;
        }

        if (!HestiaCpArgument.IsSendable(context.Password))
        {
            return PanelRefusalReason.PasswordRejected;
        }

        if (!HestiaCpDomainName.IsValid(context.DomainName))
        {
            return PanelRefusalReason.DomainInvalid;
        }

        if (!HestiaCpArgument.IsSendable(context.Package.Name))
        {
            return PanelRefusalReason.PackageUnknown;
        }

        // The client's name is optional; one that cannot be sent is refused rather than changed, and so is a contact
        // address that cannot be sent.
        var nameUnsendable = !string.IsNullOrEmpty(context.Client.Name) && !HestiaCpArgument.IsSendable(
            context.Client.Name);
        return nameUnsendable || !HestiaCpArgument.IsSendable(email) ? PanelRefusalReason.Other : null;
    }

    /// <summary>Reads the account reference of a service whose account exists.</summary>
    /// <param name="service">The service.</param>
    /// <param name="reference">The user name the create returned, when it can be sent to the panel.</param>
    /// <returns>
    /// <see langword="true"/> when <paramref name="reference"/> is set; <see langword="false"/> when the reference
    /// holds a control character, so it names no account the panel could hold.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// The service has no reference, which the host sets for every operation except a create.
    /// </exception>
    private static bool TryReference(PanelService service, [NotNullWhen(true)] out string? reference)
    {
        if (string.IsNullOrWhiteSpace(service.ProvisioningRef))
        {
            throw new ArgumentException("The service has no account reference.", nameof(service));
        }

        reference = service.ProvisioningRef;
        return HestiaCpArgument.IsSendable(reference);
    }

    /// <summary>
    /// Tells what a failed read says about the connection: a key without the permission is a failed authentication,
    /// anything else means the panel cannot be used.
    /// </summary>
    /// <param name="code">The return code of the read.</param>
    /// <returns>The outcome to report.</returns>
    private static PanelConnectionOutcome ConnectionOutcome(HestiaCpReturnCode code)
    {
        return code == HestiaCpReturnCode.Forbidden
            ? PanelConnectionOutcome.AuthenticationFailed
            : PanelConnectionOutcome.Unreachable;
    }

    /// <summary>Records why a command was refused and hands the reason back.</summary>
    /// <param name="operation">The operation that was refused.</param>
    /// <param name="server">The server the command ran on.</param>
    /// <param name="service">The service the command was for.</param>
    /// <param name="code">The return code the panel answered.</param>
    /// <param name="reason">The reason to hand to the host.</param>
    /// <returns><paramref name="reason"/>, unchanged.</returns>
    private PanelRefusalReason Refusal(
        string operation,
        PanelServerConnection server,
        PanelService service,
        HestiaCpReturnCode code,
        PanelRefusalReason reason)
    {
        Logger.LogWarning(
            "{Operation} for service {ServiceId} on server {ServerId} was refused with {ReturnCode}",
            operation,
            service.ServiceId,
            server.ServerId,
            code);
        return reason;
    }
}
