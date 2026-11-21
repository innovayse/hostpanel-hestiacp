using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// The package listing: the packages of a server with their limits in bytes and counts, sorted by name, and the answer
/// for a panel that refuses.
/// </summary>
public sealed class HestiaCpPackageListingTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds the context of a listing for the harness server.</summary>
    /// <returns>The context.</returns>
    private PanelListPackagesContext ListContext()
    {
        return new PanelListPackagesContext(_harness.Server);
    }

    /// <summary>
    /// Every package is listed by name with its limits; a limit the panel prints as unlimited is no limit, and the
    /// inode quota is always empty.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListPackages_ReportsEveryPackageWithItsLimits()
    {
        _harness.Panel.SetPackageLimits(
            "premium",
            new Dictionary<string, string>
            {
                ["DISK_QUOTA"] = "2048",
                ["BANDWIDTH"] = "10240",
                ["WEB_DOMAINS"] = "5",
                ["MAIL_ACCOUNTS"] = "20",
                ["DATABASES"] = "3",
            });

        var result = await _harness.Plugin.ListPackagesAsync(ListContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var packages = result.Value;
        Assert.NotNull(packages);
        Assert.Equal(new[] { "default", "premium" }, packages.Select(package => package.Name).ToArray());
        var premium = packages[1];
        Assert.Equal(2048L * HestiaCpQuantity.BytesPerMegabyte, premium.DiskLimitBytes);
        Assert.Equal(10240L * HestiaCpQuantity.BytesPerMegabyte, premium.BandwidthLimitBytes);
        Assert.Equal(5, premium.DomainsLimit);
        Assert.Equal(20, premium.MailboxesLimit);
        Assert.Equal(3, premium.DatabasesLimit);
        Assert.Null(premium.InodesLimit);
        var unlimited = packages[0];
        Assert.Null(unlimited.DiskLimitBytes);
        Assert.Null(unlimited.BandwidthLimitBytes);
        Assert.Null(unlimited.DomainsLimit);
        Assert.Null(unlimited.MailboxesLimit);
        Assert.Null(unlimited.DatabasesLimit);
    }

    /// <summary>The SDK's own check accepts the listing: names not empty and unique, no limit negative.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListPackages_SdkContract_IsKept()
    {
        await ProvisioningContract.AssertPackagesAreWellFormedAsync(_harness.Plugin, _harness.Server);
    }

    /// <summary>A key without the permission is refused as access denied, with nothing of the panel.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListPackages_PanelRefuses_IsRefused()
    {
        _harness.Panel.ForcedCodes["v-list-user-packages"] = 10;

        var result = await _harness.Plugin.ListPackagesAsync(ListContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Null(result.Value);
    }
}
