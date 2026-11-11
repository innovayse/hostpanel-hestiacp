using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// The promises of the SDK's panel contract, checked with the SDK's own
/// <see cref="ProvisioningContract"/> against the fake panel.
/// </summary>
public sealed class HestiaCpContractTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>A repeated create answers AlreadyApplied with the same reference and creates nothing twice.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Create_Repeated_IsIdempotent()
    {
        var first = await ProvisioningContract.AssertCreateIsIdempotentAsync(_harness.Plugin, _harness.CreateContext());

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("acme", first.ProvisioningRef);
        Assert.Single(_harness.Panel.FindUser("acme")!.Domains);
    }

    /// <summary>A repeated suspend is a success every time.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_Repeated_IsIdempotent()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        var context = new PanelSuspendContext(_harness.Server, PluginHarness.ServiceOf("acme"), "overdue");

        await ProvisioningContract.AssertSuspendIsIdempotentAsync(_harness.Plugin, context);

        Assert.True(_harness.Panel.FindUser("acme")!.Suspended);
    }

    /// <summary>A repeated unsuspend is a success every time.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Unsuspend_Repeated_IsIdempotent()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test").Suspended = true;

        await ProvisioningContract.AssertUnsuspendIsIdempotentAsync(_harness.Plugin, _harness.AccountOf("acme"));

        Assert.False(_harness.Panel.FindUser("acme")!.Suspended);
    }

    /// <summary>A repeated terminate is a success every time, and the account is gone.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Terminate_Repeated_IsIdempotent()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        var context = new PanelTerminateContext(_harness.Server, PluginHarness.ServiceOf("acme"), "cancelled");

        await ProvisioningContract.AssertTerminateIsIdempotentAsync(_harness.Plugin, context);

        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A repeated package change is a success every time, and the account ends on the new package.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_Repeated_IsIdempotent()
    {
        _harness.Panel.AddUser("acme", "default", "acme.example.test");
        var context = new PanelChangePackageContext(
            _harness.Server, PluginHarness.ServiceOf("acme"), new PanelPackage("premium"));

        await ProvisioningContract.AssertChangePackageIsIdempotentAsync(_harness.Plugin, context);

        Assert.Equal("premium", _harness.Panel.FindUser("acme")!.Package);
    }

    /// <summary>A repeated password change is a success every time.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePassword_Repeated_IsIdempotent()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        var context = new PanelChangePasswordContext(
            _harness.Server, PluginHarness.ServiceOf("acme"), "Another-Pass-2");

        await ProvisioningContract.AssertChangePasswordIsIdempotentAsync(_harness.Plugin, context);

        Assert.Equal("Another-Pass-2", _harness.Panel.FindUser("acme")!.Password);
    }

    /// <summary>An account the panel does not hold is answered as the contract says for every operation.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task UnknownAccount_IsAnsweredAsTheContractSays()
    {
        await ProvisioningContract.AssertUnknownAccountIsNotFoundAsync(
            _harness.Plugin, _harness.AccountOf("ghost"), new PanelPackage("premium"));
    }

    /// <summary>The connection test answers instead of throwing, for a panel that works.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_Reachable_Answers()
    {
        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            _harness.Plugin, new PanelTestConnectionContext(_harness.Server));

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
    }

    /// <summary>The connection test answers instead of throwing, for a panel that cannot be reached.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task TestConnection_Unreachable_Answers()
    {
        _harness.Panel.Failure = new HttpRequestException("connection refused");

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            _harness.Plugin, new PanelTestConnectionContext(_harness.Server));

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>The listing is complete, well formed and ends: every account once, no repeated cursor.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListAccounts_IsComplete()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.AddUser("beta", "premium", "beta.example.test").Suspended = true;
        _harness.Panel.AddUser("gamma");

        var accounts = await ProvisioningContract.AssertListAccountsIsCompleteAsync(_harness.Plugin, _harness.Server);

        Assert.Equal(new[] { "acme", "beta", "gamma" }, accounts.Select(account => account.ProvisioningRef).ToArray());
    }

    /// <summary>Neither a context nor a result prints a secret.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Secrets_AreNotPrinted()
    {
        var context = _harness.CreateContext();
        var created = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);
        var sso = await _harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(_harness.Server, PluginHarness.ServiceOf("acme"), null), CancellationToken.None);

        ProvisioningContract.AssertHidesSecrets(context, PluginHarness.Password, FakeHestiaPanel.AccessKey);
        ProvisioningContract.AssertHidesSecrets(created, PluginHarness.Password, FakeHestiaPanel.AccessKey);
        ProvisioningContract.AssertHidesSecrets(sso, PluginHarness.Password, FakeHestiaPanel.AccessKey);
        ProvisioningContract.AssertHidesSecrets(_harness.Server, FakeHestiaPanel.AccessKey);
    }
}
