using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;

/// <summary>Maps the wire shape of a HestiaCP user to the Domain type, in the one place that does it.</summary>
internal static class HestiaCpUserMapper
{
    /// <summary>The <c>SUSPENDED</c> value of a suspended user.</summary>
    private const string SuspendedValue = "yes";

    /// <summary>The <c>ROLE</c> value of a panel administrator.</summary>
    private const string AdministratorRole = "admin";

    /// <summary>Maps one user.</summary>
    /// <param name="name">The user name, which HestiaCP gives as the key of the object.</param>
    /// <param name="wire">The user as printed.</param>
    /// <returns>The user.</returns>
    public static HestiaCpUser ToUser(string name, HestiaCpUserWire wire)
    {
        return new HestiaCpUser(
            name,
            string.IsNullOrWhiteSpace(wire.Package) ? null : wire.Package,
            string.Equals(wire.Suspended, SuspendedValue, StringComparison.OrdinalIgnoreCase),
            string.Equals(wire.Role, AdministratorRole, StringComparison.OrdinalIgnoreCase),
            HestiaCpQuantity.BytesFromMegabytes(wire.DiskUsed),
            HestiaCpQuantity.BytesFromMegabytes(wire.DiskQuota),
            HestiaCpQuantity.BytesFromMegabytes(wire.BandwidthUsed),
            HestiaCpQuantity.BytesFromMegabytes(wire.BandwidthQuota),
            HestiaCpQuantity.CountFrom(wire.WebDomainsUsed),
            HestiaCpQuantity.CountFrom(wire.WebDomainsQuota),
            HestiaCpQuantity.CountFrom(wire.MailAccountsUsed),
            HestiaCpQuantity.CountFrom(wire.MailAccountsQuota),
            HestiaCpQuantity.CountFrom(wire.DatabasesUsed),
            HestiaCpQuantity.CountFrom(wire.DatabasesQuota),
            string.IsNullOrWhiteSpace(wire.Shell) ? null : wire.Shell);
    }
}
