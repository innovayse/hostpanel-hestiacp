using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>The connection test and the account listing: every outcome, and what each reveals.</summary>
public class HestiaCpConnectionAndListingTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>A reachable panel with a good key is Connected, with its version and the number of hosting accounts (the administrator is not one).</summary>
    [Fact]
    public async Task TestConnection_GoodKey_ConnectsWithVersionAndAccountCount()
    {
        _harness.Panel.AddUser("acme");
        _harness.Panel.AddUser("beta");

        var result = await _harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal("1.8.12", result.Version);
        Assert.Equal(2, result.AccountCount);
    }

    /// <summary>A server with no saved key is NotConfigured, and nothing is sent.</summary>
    [Fact]
    public async Task TestConnection_NoSavedKey_IsNotConfigured()
    {
        var result = await _harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(PluginHarness.Connection(null)), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>A key the panel rejects is AuthenticationFailed.</summary>
    [Fact]
    public async Task TestConnection_WrongKey_IsAuthenticationFailed()
    {
        var result = await _harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(PluginHarness.Connection("OTHER:key")), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
        Assert.Null(result.Version);
        Assert.Null(result.AccountCount);
    }

    /// <summary>A server that answers something that is not the panel's API is Unreachable.</summary>
    [Fact]
    public async Task TestConnection_ForeignAnswer_IsUnreachable()
    {
        _harness.Panel.ForcedStatus = HttpStatusCode.NotFound;

        var result = await _harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(_harness.Server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A server address that cannot be turned into a URL is Unreachable, not an exception.</summary>
    [Fact]
    public async Task TestConnection_MalformedHost_IsUnreachable()
    {
        var server = new PanelServerConnection(1, "test-server", "bad host/path", null, null, true, null, FakeHestiaPanel.AccessKey, null);

        var result = await _harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A cancelled test is cancellation, not an Unreachable answer.</summary>
    [Fact]
    public async Task TestConnection_Cancelled_ThrowsOperationCanceled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(_harness.Server), cancelled.Token));
    }

    /// <summary>The listing holds hosting accounts only, in a stable order, with their state, package and login page; there is one page.</summary>
    [Fact]
    public async Task ListAccounts_Users_ListsAccountsWithoutTheAdministrator()
    {
        _harness.Panel.AddUser("beta", "premium").Suspended = true;
        _harness.Panel.AddUser("acme", "default");

        var result = await _harness.Plugin.ListAccountsAsync(new PanelListAccountsContext(_harness.Server, null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.NextCursor);
        Assert.Equal(new[] { "acme", "beta" }, result.Accounts.Select(account => account.ProvisioningRef).ToArray());
        Assert.Equal(PanelAccountStatus.Active, result.Accounts[0].Status);
        Assert.Equal(PanelAccountStatus.Suspended, result.Accounts[1].Status);
        Assert.Equal("premium", result.Accounts[1].PackageName);
        Assert.Equal("https://panel.example.test:8083/login/", result.Accounts[0].ControlPanelUrl);
    }

    /// <summary>A key the panel rejects is a refused listing as access denied.</summary>
    [Fact]
    public async Task ListAccounts_WrongKey_RefusesAsAccessDenied()
    {
        var result = await _harness.Plugin.ListAccountsAsync(new PanelListAccountsContext(PluginHarness.Connection("OTHER:key"), null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(result.Accounts);
    }
}
