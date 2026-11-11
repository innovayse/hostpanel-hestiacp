using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Application;

/// <summary>
/// Maps a HestiaCP user to the account and usage records of the host contract, in the one place that does it.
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
        return new PanelUsage(
            user.DiskUsedBytes, user.DiskLimitBytes, user.BandwidthUsedBytes, user.BandwidthLimitBytes, readAt);
    }
}
