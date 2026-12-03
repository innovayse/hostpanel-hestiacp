using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>The connection test and the account listing: every outcome, and what each reveals.</summary>
public sealed class HestiaCpConnectionAndListingTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>
    /// A reachable panel with a good key is Connected, with its version and the number of hosting accounts (the
    /// administrator is not one).
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_GoodKey_ConnectsWithVersionAndAccountCount()
    {
        _harness.Panel.AddUser("acme");
        _harness.Panel.AddUser("beta");

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal("1.8.12", result.Version);
        Assert.Equal(2, result.AccountCount);
    }

    /// <summary>A server with no saved key is NotConfigured, and nothing is sent.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_NoSavedKey_IsNotConfigured()
    {
        var context = new PanelTestConnectionContext(PluginHarness.Connection(null));

        var result = await _harness.Plugin.TestConnectionAsync(context, CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>A key the panel rejects is AuthenticationFailed.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_WrongKey_IsAuthenticationFailed()
    {
        var context = new PanelTestConnectionContext(PluginHarness.Connection(FakeHestiaPanel.WrongAccessKey));

        var result = await _harness.Plugin.TestConnectionAsync(context, CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
        Assert.Null(result.Version);
        Assert.Null(result.AccountCount);
    }

    /// <summary>A server that answers something that is not the panel's API is Unreachable.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_ForeignAnswer_IsUnreachable()
    {
        _harness.Panel.ForcedStatus = HttpStatusCode.NotFound;

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A server address that cannot be turned into a URL is Unreachable, not an exception.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_MalformedHost_IsUnreachable()
    {
        var server = new PanelServerConnection(
            1, "test-server", "bad host/path", null, null, true, null, FakeHestiaPanel.AccessKey, null);

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A cancelled test is cancellation, not an Unreachable answer.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_Cancelled_ThrowsOperationCanceled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _harness.Plugin.TestConnectionAsync(
                new PanelTestConnectionContext(_harness.Server), cancelled.Token));
    }

    /// <summary>
    /// The listing holds hosting accounts only, in a stable order, with their state, package and login
    /// page; there is one page.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListAccounts_Users_ListsAccountsWithoutTheAdministrator()
    {
        _harness.Panel.AddUser("beta", "premium").Suspended = true;
        _harness.Panel.AddUser("acme", "default");

        var result = await _harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(_harness.Server, null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.NextCursor);
        Assert.Equal(new[] { "acme", "beta" }, result.Accounts.Select(account => account.ProvisioningRef).ToArray());
        Assert.Equal(PanelAccountStatus.Active, result.Accounts[0].Status);
        Assert.Equal(PanelAccountStatus.Suspended, result.Accounts[1].Status);
        Assert.Equal("premium", result.Accounts[1].PackageName);
        Assert.Equal("https://panel.example.test:8083/login/", result.Accounts[0].ControlPanelUrl);
    }

    /// <summary>A key the panel does not accept is an exception for a listing, not a refusal.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListAccounts_WrongKey_ThrowsAccessRejected()
    {
        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _harness.Plugin.ListAccountsAsync(
                new PanelListAccountsContext(PluginHarness.Connection(FakeHestiaPanel.WrongAccessKey), null),
                CancellationToken.None));
    }

    /// <summary>
    /// A disabled API and a key without the permission are a failed authentication for the connection test, as a wrong
    /// key is.
    /// </summary>
    /// <param name="code">The return code the panel answers.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(10)]
    [InlineData(21)]
    public async Task TestConnection_AccessCodes_AreAuthenticationFailed(int code)
    {
        _harness.Panel.ForcedCodes["v-list-users"] = code;

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A panel whose API is switched off answers an error status with the code in the body; the connection test reports
    /// it as a failed authentication, as it does a disabled API answered any other way.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_ApiDisabledWithAnErrorStatus_IsAuthenticationFailed()
    {
        _harness.Panel.ForcedStatus = System.Net.HttpStatusCode.BadRequest;
        _harness.Panel.ForcedStatusBody = "11";

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A failure reading the version fails the test with the code's meaning, instead of reporting a
    /// connection without a version.
    /// </summary>
    /// <param name="code">The return code the panel answers to the version read.</param>
    /// <param name="expected">The outcome the test reports.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(10, PanelConnectionOutcome.AuthenticationFailed)]
    [InlineData(2, PanelConnectionOutcome.Unreachable)]
    [InlineData(14, PanelConnectionOutcome.Unreachable)]
    public async Task TestConnection_VersionReadFails_HonoursTheCode(int code, PanelConnectionOutcome expected)
    {
        _harness.Panel.ForcedCodes["v-list-sys-config"] = code;

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(expected, result.Outcome);
        Assert.Null(result.Version);
    }

    /// <summary>A server answering 503 is Unreachable for the connection test, as the 404 case is.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_ServiceUnavailable_IsUnreachable()
    {
        _harness.Panel.ForcedStatus = HttpStatusCode.ServiceUnavailable;

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A server with 1600 accounts is listed in one page, each account once, with no cursor.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListAccounts_ManyUsers_AreOnePageWithoutDuplicates()
    {
        const int count = 1600;
        for (var index = 0; index < count; index++)
        {
            _harness.Panel.AddUser("user" + index.ToString("D4", System.Globalization.CultureInfo.InvariantCulture));
        }

        var result = await _harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(_harness.Server, null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(count, result.Accounts.Count);
        Assert.Equal(count, result.Accounts.Select(account => account.ProvisioningRef).Distinct().Count());
        Assert.Null(result.NextCursor);
    }

    /// <summary>
    /// The listing is always one page: a cursor from the host changes nothing, so following it never loops and never
    /// skips an account.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListAccounts_WithACursor_IsStillTheWholeListWithoutANextCursor()
    {
        _harness.Panel.AddUser("acme");
        _harness.Panel.AddUser("beta");

        var result = await _harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(_harness.Server, "acme"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, result.Accounts.Count);
        Assert.Null(result.NextCursor);
    }

    /// <summary>A panel that prints an empty version is connected without a version, not failed.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_EmptyVersion_ConnectsWithoutAVersion()
    {
        _harness.Panel.Version = string.Empty;

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Null(result.Version);
    }

    /// <summary>A role printed in capitals still marks an administrator, who is neither counted nor listed.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListAccounts_RoleInCapitals_LeavesTheAdministratorOut()
    {
        _harness.Panel.AddUser("boss").Role = "ADMIN";
        _harness.Panel.AddUser("acme");

        var list = await _harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(_harness.Server, null), CancellationToken.None);
        var test = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(new[] { "acme" }, list.Accounts.Select(account => account.ProvisioningRef).ToArray());
        Assert.Equal(1, test.AccountCount);
    }

    /// <summary>
    /// A server port outside the range of TCP ports is Unreachable for the connection test, not an exception.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_PortOutOfRange_IsUnreachable()
    {
        var server = PluginHarness.Connection(FakeHestiaPanel.AccessKey) with { Port = 0 };

        var result = await _harness.Plugin.TestConnectionAsync(
            new PanelTestConnectionContext(server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }
}
