using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Application;

/// <summary>
/// Maps HestiaCP users and packages to the account, usage and package records of the host contract, in the one place
/// that does it.
/// </summary>
internal static class HestiaCpAccountMapper
{
    /// <summary>
    /// Maps a user to a listed account. The domain is left empty: the user listing does not carry it.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="controlPanelUrl">The address of the panel's login page.</param>
    /// <returns>The account.</returns>
    public static PanelAccount ToAccount(HestiaCpUser user, string controlPanelUrl)
    {
        var status = user.IsSuspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active;
        return new PanelAccount(user.Name, null, status, user.Package, controlPanelUrl);
    }

    /// <summary>Maps a user to the usage figures the panel reports for it.</summary>
    /// <param name="user">The user.</param>
    /// <param name="readAt">When the figures were read.</param>
    /// <returns>The usage.</returns>
    public static PanelUsage ToUsage(HestiaCpUser user, DateTimeOffset readAt)
    {
        // HestiaCP counts no inodes, so the inode figures stay empty.
        return new PanelUsage(
            user.DiskUsedBytes, user.DiskLimitBytes, user.BandwidthUsedBytes, user.BandwidthLimitBytes, readAt)
        {
            DomainsUsed = user.DomainsUsed,
            DomainsLimit = user.DomainsLimit,
            MailboxesUsed = user.MailboxesUsed,
            MailboxesLimit = user.MailboxesLimit,
            DatabasesUsed = user.DatabasesUsed,
            DatabasesLimit = user.DatabasesLimit,
        };
    }

    /// <summary>Maps a package to the package record of the host contract.</summary>
    /// <param name="package">The package.</param>
    /// <returns>The package with its limits; the inode quota is empty because HestiaCP has none.</returns>
    public static PanelPackageDetails ToPackageDetails(HestiaCpPackage package)
    {
        return new PanelPackageDetails(
            package.Name,
            package.DiskLimitBytes,
            package.BandwidthLimitBytes,
            null,
            package.MailboxesLimit,
            package.DatabasesLimit,
            package.DomainsLimit);
    }
}
