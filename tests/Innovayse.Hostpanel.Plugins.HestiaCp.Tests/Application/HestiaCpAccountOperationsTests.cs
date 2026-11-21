using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// Suspend, unsuspend, terminate, package and password changes, usage and single sign on: what each answers
/// beyond the contract checks.
/// </summary>
public sealed class HestiaCpAccountOperationsTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Suspending an account the panel does not hold is NotFound.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(_harness.Server, PluginHarness.ServiceOf("ghost"), "overdue"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>The first suspend does the work and the repeat reports it was already done.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_ActiveAccount_SucceedsThenIsAlreadyApplied()
    {
        _harness.Panel.AddUser("acme");
        var context = new PanelSuspendContext(_harness.Server, PluginHarness.ServiceOf("acme"), "overdue");

        var first = await _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None);
        var second = await _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
    }

    /// <summary>
    /// A key the panel does not accept is an exception, not a refusal: it is a wrong server setting, and
    /// the account is untouched.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_WrongKey_ThrowsAccessRejected()
    {
        _harness.Panel.AddUser("acme");
        var context = new PanelSuspendContext(
            PluginHarness.Connection(FakeHestiaPanel.WrongAccessKey), PluginHarness.ServiceOf("acme"), "overdue");

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None));
        Assert.False(_harness.Panel.FindUser("acme")!.Suspended);
    }

    /// <summary>
    /// A valid key that lacks the permission, return code 10, is the one refusal reported as access denied.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_ForbiddenCode_RefusesAsAccessDenied()
    {
        _harness.Panel.AddUser("acme");
        _harness.Panel.ForcedCodes["v-suspend-user"] = 10;

        var result = await _harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(_harness.Server, PluginHarness.ServiceOf("acme"), "overdue"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A server address that is not a host name is a wrong server setting, raised for an account operation too and
    /// not answered as a refusal.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_MalformedHost_ThrowsServerSettingException()
    {
        var server = new PanelServerConnection(
            1, "test-server", "bad host/path", null, null, true, null, FakeHestiaPanel.AccessKey, null);

        await Assert.ThrowsAsync<HestiaCpServerSettingException>(
            () => _harness.Plugin.SuspendAccountAsync(
                new PanelSuspendContext(server, PluginHarness.ServiceOf("acme"), "overdue"), CancellationToken.None));
    }

    /// <summary>Terminating removes the account and its user.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Terminate_ExistingAccount_RemovesIt()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");

        var result = await _harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(_harness.Server, PluginHarness.ServiceOf("acme"), "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A refusal over an account that still exists is a refusal, not a success.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Terminate_RefusedWhileTheAccountStays_IsRefused()
    {
        _harness.Panel.AddUser("acme");
        _harness.Panel.ForcedCodes["v-delete-user"] = 10;

        var result = await _harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(_harness.Server, PluginHarness.ServiceOf("acme"), "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.NotNull(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A package the panel does not have is refused, and the account stays where it was.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_UnknownPackage_RefusesAsPackageUnknown()
    {
        _harness.Panel.AddUser("acme", "default");

        var result = await _harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(
                _harness.Server, PluginHarness.ServiceOf("acme"), new PanelPackage("missing")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal("default", _harness.Panel.FindUser("acme")!.Package);
    }

    /// <summary>An account already on the package is not sent to the panel again.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_AlreadyOnThePackage_WritesNothing()
    {
        _harness.Panel.AddUser("acme", "premium");

        var result = await _harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(
                _harness.Server, PluginHarness.ServiceOf("acme"), new PanelPackage("premium")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-change-user-package");
    }

    /// <summary>
    /// An account already on the package is answered before the package list is read, so a package the list no longer
    /// holds does not turn the repeat into a refusal.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_AlreadyOnAPackageTheListLacks_IsAlreadyApplied()
    {
        _harness.Panel.AddUser("acme", "legacy");

        var result = await _harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(_harness.Server, PluginHarness.ServiceOf("acme"), new PanelPackage("legacy")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-list-user-packages");
    }

    /// <summary>A password the panel's policy rejects is refused as such and the old password stays.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePassword_WeakPassword_RefusesAsPasswordRejected()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(_harness.Server, PluginHarness.ServiceOf("acme"), "short"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal("Initial-Pass-1", _harness.Panel.FindUser("acme")!.Password);
    }

    /// <summary>Changing the password of an unknown account is NotFound.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePassword_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(_harness.Server, PluginHarness.ServiceOf("ghost"), "Another-Pass-2"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A refused password change writes neither the old nor the new password to the log.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePassword_Refused_LogsNoPassword()
    {
        _harness.Panel.AddUser("acme");

        await _harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(_harness.Server, PluginHarness.ServiceOf("acme"), "Tiny-1"),
            CancellationToken.None);

        Assert.NotEmpty(_harness.Logger.Lines);
        Assert.All(_harness.Logger.Lines, line => Assert.DoesNotContain("Tiny-1", line));
        Assert.All(_harness.Logger.Lines, line => Assert.DoesNotContain(FakeHestiaPanel.AccessKey, line));
        Assert.All(_harness.Logger.Lines, line => Assert.DoesNotContain("Initial-Pass-1", line));
    }

    /// <summary>
    /// Usage is the disk and traffic figures in bytes, with no limit where the panel says unlimited,
    /// stamped with the read time.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetUsage_ExistingAccount_ReportsFiguresInBytes()
    {
        var user = _harness.Panel.AddUser("acme");
        user.DiskUsed = "5";
        user.DiskQuota = "100";
        user.BandwidthUsed = "7";

        var result = await _harness.Plugin.GetUsageAsync(_harness.AccountOf("acme"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(5L * HestiaCpQuantity.BytesPerMegabyte, result.Usage!.DiskUsedBytes);
        Assert.Equal(100L * HestiaCpQuantity.BytesPerMegabyte, result.Usage.DiskLimitBytes);
        Assert.Equal(7L * HestiaCpQuantity.BytesPerMegabyte, result.Usage.BandwidthUsedBytes);
        Assert.Null(result.Usage.BandwidthLimitBytes);
        Assert.Equal(PluginHarness.Now, result.Usage.ReadAt);
    }

    /// <summary>
    /// Usage also reports the web domains, mail accounts and databases in use with their limits, and no inode figure,
    /// which HestiaCP does not count. A limit the panel prints as unlimited is no limit.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetUsage_ExistingAccount_ReportsTheCountsAndTheirLimits()
    {
        var user = _harness.Panel.AddUser("acme");
        user.WebDomainsUsed = "2";
        user.WebDomainsQuota = "10";
        user.MailAccountsUsed = "4";
        user.DatabasesUsed = "1";
        user.DatabasesQuota = "5";

        var result = await _harness.Plugin.GetUsageAsync(_harness.AccountOf("acme"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var usage = result.Usage!;
        Assert.Equal(2, usage.DomainsUsed);
        Assert.Equal(10, usage.DomainsLimit);
        Assert.Equal(4, usage.MailboxesUsed);
        Assert.Null(usage.MailboxesLimit);
        Assert.Equal(1, usage.DatabasesUsed);
        Assert.Equal(5, usage.DatabasesLimit);
        Assert.Null(usage.InodesUsed);
        Assert.Null(usage.InodesLimit);
    }

    /// <summary>
    /// Single sign on is reported as not supported, whatever the account: HestiaCP has no command for it.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateSsoLink_AnyAccount_IsNotSupported()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(_harness.Server, PluginHarness.ServiceOf("acme"), "203.0.113.5"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Null(result.Url);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>
    /// An operation on a service with no account reference is a caller error, raised before the panel is touched.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_ServiceWithoutReference_Throws()
    {
        var context = new PanelSuspendContext(_harness.Server, new PanelService(7, null), "overdue");

        await Assert.ThrowsAsync<ArgumentException>(
            () => _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None));
        Assert.Empty(_harness.Panel.Commands);
    }
}
