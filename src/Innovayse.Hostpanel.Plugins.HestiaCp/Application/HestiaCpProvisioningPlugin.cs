using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Application;

/// <summary>
/// The HestiaCP control panel as a Hostpanel provisioning plugin. A hosting account is a HestiaCP user with one web
/// domain, and the user name is the account reference the host stores. One instance serves every HestiaCP server: the
/// server and its access key arrive in each call, and nothing is kept between calls.
/// </summary>
/// <remarks>
/// Every operation honours the idempotency promises of <see cref="IProvisioningPanelPlugin"/>: a refusal that means the
/// wanted state is already reached (the user exists, is suspended, is gone) is answered from what the panel then holds.
/// HestiaCP has no command that issues a sign-in link, so single sign on is answered as not supported, never faked.
/// </remarks>
public sealed class HestiaCpProvisioningPlugin : IProvisioningPanelPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "hestiacp";

    /// <summary>The server module id the plugin serves, as listed in <c>serverModules</c> of plugin.json.</summary>
    public const string ServerModuleId = "hestiacp";

    /// <summary>Structured logger; it receives return codes and ids, never a password, a key or panel text.</summary>
    private readonly ILogger<HestiaCpProvisioningPlugin> _logger;

    /// <summary>The commands the plugin runs on the panel.</summary>
    private readonly IHestiaCpApi _api;

    /// <summary>The clock the usage read time comes from.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the plugin; called by the plugin activator through its public constructor.</summary>
    /// <param name="transport">The host's transport, the only way the plugin reaches a panel.</param>
    /// <param name="logger">Structured logger.</param>
    public HestiaCpProvisioningPlugin(IPanelTransport transport, ILogger<HestiaCpProvisioningPlugin> logger)
        : this(transport, logger, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the plugin with an explicit clock. Internal on purpose, so the activator only ever sees the
    /// public constructor (a bare clock is not something the host registers for plugins).
    /// </summary>
    /// <param name="transport">The host's transport, the only way the plugin reaches a panel.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the usage read time comes from.</param>
    internal HestiaCpProvisioningPlugin(IPanelTransport transport, ILogger<HestiaCpProvisioningPlugin> logger, TimeProvider time)
    {
        _logger = logger;
        _api = new HestiaCpApiClient(transport);
        _time = time;
    }

    /// <inheritdoc/>
    public async Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        var server = context.Server;
        var email = context.Client.Email;
        if (string.IsNullOrWhiteSpace(email))
        {
            // HestiaCP cannot create a user without a contact address, and inventing one would put a made-up address on a real account.
            _logger.LogWarning("Create refused for service {ServiceId} on server {ServerId}: the client has no e-mail address", context.Service.ServiceId, server.ServerId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        // What the panel would misread is answered here, before any request, so the panel's own refusal text is never needed to tell why.
        if (!HestiaCpArgument.IsSendable(context.Username))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.UsernameInvalid);
        }

        if (!HestiaCpArgument.IsSendable(context.Password))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.PasswordRejected);
        }

        if (!HestiaCpDomainName.IsValid(context.DomainName))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.DomainInvalid);
        }

        var packages = await _api.ListPackagesAsync(server, ct);
        if (packages.Code != HestiaCpReturnCode.Ok)
        {
            return PanelCreateResult.Refused(Refusal(nameof(CreateAccountAsync), server, context.Service, packages.Code, HestiaCpRefusals.ForOther(packages.Code)));
        }

        if (!packages.Value!.Contains(context.Package.Name, StringComparer.Ordinal))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var loginUrl = HestiaCpAddress.LoginUrl(server.Hostname, server.Port, server.UseSsl);
        var added = await _api.AddUserAsync(server, context.Username, context.Password, email, context.Package.Name, context.Client.Name, ct);
        if (added == HestiaCpReturnCode.Exists)
        {
            return await ExistingAccountAsync(context, loginUrl, ct);
        }

        if (added != HestiaCpReturnCode.Ok)
        {
            return PanelCreateResult.Refused(Refusal(nameof(CreateAccountAsync), server, context.Service, added, HestiaCpRefusals.ForNewUser(added)));
        }

        var domain = await _api.AddWebDomainAsync(server, context.Username, context.DomainName, ct);
        if (domain != HestiaCpReturnCode.Ok)
        {
            // The user was created by this very call, so it is removed again: a refused domain must not leave a half account that the next attempt would take for finished.
            var removed = await _api.DeleteUserAsync(server, context.Username, ct);
            if (removed is not (HestiaCpReturnCode.Ok or HestiaCpReturnCode.NotExist))
            {
                _logger.LogError("Rolling back the user of service {ServiceId} on server {ServerId} answered {ReturnCode}", context.Service.ServiceId, server.ServerId, removed);
                throw new InvalidOperationException("The account could not be rolled back after the domain was refused, so its state on the panel is unknown.");
            }

            return PanelCreateResult.Refused(Refusal(nameof(CreateAccountAsync), server, context.Service, domain, HestiaCpRefusals.ForDomain(domain)));
        }

        return PanelCreateResult.Created(context.Username, loginUrl);
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> SuspendAccountAsync(PanelSuspendContext context, CancellationToken ct)
    {
        var code = await _api.SuspendUserAsync(context.Server, Reference(context.Service), ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.Suspended:
                return PanelActionResult.AlreadyDone();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.NotFound();
            default:
                return PanelActionResult.Refused(Refusal(nameof(SuspendAccountAsync), context.Server, context.Service, code, HestiaCpRefusals.ForOther(code)));
        }
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> UnsuspendAccountAsync(PanelAccountContext context, CancellationToken ct)
    {
        var code = await _api.UnsuspendUserAsync(context.Server, Reference(context.Service), ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.Unsuspended:
                return PanelActionResult.AlreadyDone();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.NotFound();
            default:
                return PanelActionResult.Refused(Refusal(nameof(UnsuspendAccountAsync), context.Server, context.Service, code, HestiaCpRefusals.ForOther(code)));
        }
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> TerminateAccountAsync(PanelTerminateContext context, CancellationToken ct)
    {
        var userName = Reference(context.Service);
        var code = await _api.DeleteUserAsync(context.Server, userName, ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.AlreadyDone();
            default:
                // A refusal over an account that is already gone still reaches the wanted state; only a refusal over a live account is one.
                var lookup = await _api.GetUserAsync(context.Server, userName, ct);
                return lookup.Code == HestiaCpReturnCode.NotExist
                    ? PanelActionResult.AlreadyDone()
                    : PanelActionResult.Refused(Refusal(nameof(TerminateAccountAsync), context.Server, context.Service, code, HestiaCpRefusals.ForOther(code)));
        }
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        var userName = Reference(context.Service);
        var user = await _api.GetUserAsync(context.Server, userName, ct);
        if (user.Code == HestiaCpReturnCode.NotExist)
        {
            return PanelActionResult.NotFound();
        }

        if (user.Code != HestiaCpReturnCode.Ok)
        {
            return PanelActionResult.Refused(Refusal(nameof(ChangePackageAsync), context.Server, context.Service, user.Code, HestiaCpRefusals.ForOther(user.Code)));
        }

        if (string.Equals(user.Value!.Package, context.Package.Name, StringComparison.Ordinal))
        {
            return PanelActionResult.AlreadyDone();
        }

        var packages = await _api.ListPackagesAsync(context.Server, ct);
        if (packages.Code != HestiaCpReturnCode.Ok)
        {
            return PanelActionResult.Refused(Refusal(nameof(ChangePackageAsync), context.Server, context.Service, packages.Code, HestiaCpRefusals.ForOther(packages.Code)));
        }

        if (!packages.Value!.Contains(context.Package.Name, StringComparer.Ordinal))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var code = await _api.ChangePackageAsync(context.Server, userName, context.Package.Name, ct);
        return code == HestiaCpReturnCode.Ok
            ? PanelActionResult.Done()
            : PanelActionResult.Refused(Refusal(nameof(ChangePackageAsync), context.Server, context.Service, code, HestiaCpRefusals.ForPackage(code)));
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        var code = await _api.ChangePasswordAsync(context.Server, Reference(context.Service), context.NewPassword, ct);
        switch (code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelActionResult.Done();
            case HestiaCpReturnCode.NotExist:
                return PanelActionResult.NotFound();
            default:
                return PanelActionResult.Refused(Refusal(nameof(ChangePasswordAsync), context.Server, context.Service, code, HestiaCpRefusals.ForPassword(code)));
        }
    }

    /// <inheritdoc/>
    /// <remarks>HestiaCP offers no API command that signs a user in; its "login as user" works only inside an administrator's own browser session.</remarks>
    public Task<PanelSsoResult> CreateSsoLinkAsync(PanelSsoContext context, CancellationToken ct)
    {
        return Task.FromResult(PanelSsoResult.NotSupported());
    }

    /// <inheritdoc/>
    public async Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        var user = await _api.GetUserAsync(context.Server, Reference(context.Service), ct);
        switch (user.Code)
        {
            case HestiaCpReturnCode.Ok:
                return PanelUsageResult.Read(HestiaCpAccountMapper.ToUsage(user.Value!, _time.GetUtcNow()));
            case HestiaCpReturnCode.NotExist:
                return PanelUsageResult.NotFound();
            default:
                return PanelUsageResult.Refused(Refusal(nameof(GetUsageAsync), context.Server, context.Service, user.Code, HestiaCpRefusals.ForOther(user.Code)));
        }
    }

    /// <inheritdoc/>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var server = context.Server;
        if (string.IsNullOrWhiteSpace(server.AccessHash))
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var users = await _api.ListUsersAsync(server, ct);
            if (users.Code != HestiaCpReturnCode.Ok)
            {
                _logger.LogWarning("Connection test of server {ServerId} answered {ReturnCode}", server.ServerId, users.Code);
                return PanelConnectionTestResult.Failed(
                    HestiaCpReturnCodes.IsAccessDenied(users.Code) ? PanelConnectionOutcome.AuthenticationFailed : PanelConnectionOutcome.Unreachable);
            }

            var version = await _api.GetVersionAsync(server, ct);
            return PanelConnectionTestResult.Connected(version.Value, users.Value!.Count(user => !user.IsAdministrator));
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // The test exists to answer "can the host reach the panel": a refused address, a timeout or a foreign answer is that answer.
            _logger.LogWarning(exception, "Connection test of server {ServerId} could not reach the panel", server.ServerId);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <inheritdoc/>
    /// <remarks>HestiaCP lists every user in one answer, so there is one page and no cursor. Administrators are not hosting accounts and are left out.</remarks>
    public async Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        var users = await _api.ListUsersAsync(context.Server, ct);
        if (users.Code != HestiaCpReturnCode.Ok)
        {
            _logger.LogWarning("Listing accounts of server {ServerId} answered {ReturnCode}", context.Server.ServerId, users.Code);
            return PanelAccountListResult.Refused(HestiaCpRefusals.ForOther(users.Code));
        }

        var loginUrl = HestiaCpAddress.LoginUrl(context.Server.Hostname, context.Server.Port, context.Server.UseSsl);
        var accounts = users.Value!
            .Where(user => !user.IsAdministrator)
            .OrderBy(user => user.Name, StringComparer.Ordinal)
            .Select(user => HestiaCpAccountMapper.ToAccount(user, loginUrl))
            .ToList();
        return PanelAccountListResult.Page(accounts, null);
    }

    /// <summary>Answers a create for a user name the panel already holds: reads the account and completes it when an earlier attempt stopped before the domain.</summary>
    /// <param name="context">The create being repeated.</param>
    /// <param name="loginUrl">The address of the panel's login page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The existing account, or a refusal when it cannot be read or completed.</returns>
    private async Task<PanelCreateResult> ExistingAccountAsync(PanelCreateAccountContext context, string loginUrl, CancellationToken ct)
    {
        var domains = await _api.ListWebDomainsAsync(context.Server, context.Username, ct);
        if (domains.Code != HestiaCpReturnCode.Ok)
        {
            return PanelCreateResult.Refused(Refusal(nameof(CreateAccountAsync), context.Server, context.Service, domains.Code, HestiaCpRefusals.ForOther(domains.Code)));
        }

        var existing = domains.Value!.FirstOrDefault();
        if (existing is null)
        {
            var added = await _api.AddWebDomainAsync(context.Server, context.Username, context.DomainName, ct);
            if (added != HestiaCpReturnCode.Ok)
            {
                return PanelCreateResult.Refused(Refusal(nameof(CreateAccountAsync), context.Server, context.Service, added, HestiaCpRefusals.ForDomain(added)));
            }

            existing = context.DomainName;
        }

        return PanelCreateResult.AlreadyExists(context.Username, existing, loginUrl);
    }

    /// <summary>Reads the account reference of a service whose account exists.</summary>
    /// <param name="service">The service.</param>
    /// <returns>The user name the create returned.</returns>
    /// <exception cref="ArgumentException">The service has no reference, which the host sets for every operation except a create.</exception>
    private static string Reference(PanelService service)
    {
        return string.IsNullOrWhiteSpace(service.ProvisioningRef)
            ? throw new ArgumentException("The service has no account reference.", nameof(service))
            : service.ProvisioningRef;
    }

    /// <summary>Records why a command was refused and hands the reason back.</summary>
    /// <param name="operation">The operation that was refused.</param>
    /// <param name="server">The server the command ran on.</param>
    /// <param name="service">The service the command was for.</param>
    /// <param name="code">The return code the panel answered.</param>
    /// <param name="reason">The reason to hand to the host.</param>
    /// <returns><paramref name="reason"/>, unchanged.</returns>
    private PanelRefusalReason Refusal(string operation, PanelServerConnection server, PanelService service, HestiaCpReturnCode code, PanelRefusalReason reason)
    {
        _logger.LogWarning("{Operation} for service {ServiceId} on server {ServerId} was refused with {ReturnCode}", operation, service.ServiceId, server.ServerId, code);
        return reason;
    }
}
