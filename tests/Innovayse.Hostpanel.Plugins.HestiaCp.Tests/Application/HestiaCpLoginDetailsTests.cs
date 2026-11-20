using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// The login details of an account: the user name, the domain, the server address and the panel's login page, with no
/// password, and the answers for an unknown account and a panel that refuses.
/// </summary>
public sealed class HestiaCpLoginDetailsTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>The details name the user, its first domain, the server and the login page, and hold no password.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetLoginDetails_ExistingAccount_ReturnsTheWhereToSignInAndNoPassword()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        var server = _harness.Server with { IpAddress = "192.0.2.10" };

        var result = await _harness.Plugin.GetLoginDetailsAsync(
            new PanelAccountContext(server, PluginHarness.ServiceOf("acme")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var details = result.Value;
        Assert.NotNull(details);
        Assert.Equal("acme", details.Username);
        Assert.Null(details.Password);
        Assert.Equal("acme.example.test", details.Domain);
        Assert.Equal("192.0.2.10", details.ServerIp);
        Assert.Equal("https://panel.example.test:8083/login/", details.LoginUrl);
    }

    /// <summary>An account with no domain yet still has details, without a domain.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetLoginDetails_AccountWithoutADomain_HasNoDomain()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.GetLoginDetailsAsync(_harness.AccountOf("acme"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Null(result.Value.Domain);
    }

    /// <summary>The SDK's own checks accept the details and the answer for an unknown account.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetLoginDetails_SdkContract_IsKept()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");

        await ProvisioningContract.AssertLoginDetailsAreReadableAsync(_harness.Plugin, _harness.AccountOf("acme"));
        await ProvisioningContract.AssertUnknownAccountLoginIsNotFoundAsync(_harness.Plugin, _harness.AccountOf("ghost"));
    }

    /// <summary>A reference that names no account the panel could hold is NotFound, and nothing is sent.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetLoginDetails_ReferenceWithControlCharacter_IsNotFoundWithoutARequest()
    {
        var result = await _harness.Plugin.GetLoginDetailsAsync(
            _harness.AccountOf("ac\nme"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>A key without the permission is refused as access denied, and nothing of the panel is returned.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetLoginDetails_PanelRefuses_IsRefused()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedCodes["v-list-web-domains"] = 10;

        var result = await _harness.Plugin.GetLoginDetailsAsync(_harness.AccountOf("acme"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Null(result.Value);
    }
}
