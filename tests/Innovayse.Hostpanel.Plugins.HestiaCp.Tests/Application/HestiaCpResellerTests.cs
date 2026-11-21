using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// HestiaCP has no resellers: a reseller create is refused and never made into a user, and a reseller listing is empty,
/// both without a request. The user level behaves as before.
/// </summary>
public sealed class HestiaCpResellerTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>A create for the reseller level is refused with Other, sends nothing and makes no user.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Create_ResellerLevel_IsRefusedWithoutARequest()
    {
        var context = _harness.CreateContext() with { Level = PanelAccountLevel.Reseller };

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A create for the user level is an ordinary create.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Create_UserLevel_CreatesTheUser()
    {
        var context = _harness.CreateContext() with { Level = PanelAccountLevel.User };

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A listing of the reseller level is an empty page without a request, even when users exist.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListAccounts_ResellerLevel_IsAnEmptyPageWithoutARequest()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        var context = new PanelListAccountsContext(_harness.Server, null) { Level = PanelAccountLevel.Reseller };

        var result = await _harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Accounts);
        Assert.Null(result.NextCursor);
        Assert.Empty(_harness.Panel.Commands);
    }
}
