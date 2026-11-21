using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;

/// <summary>Maps the wire shape of a HestiaCP package to the Domain type, in the one place that does it.</summary>
internal static class HestiaCpPackageMapper
{
    /// <summary>Maps one package.</summary>
    /// <param name="name">The package name, which HestiaCP gives as the key of the object.</param>
    /// <param name="wire">The package as printed.</param>
    /// <returns>The package.</returns>
    public static HestiaCpPackage ToPackage(string name, HestiaCpPackageWire wire)
    {
        return new HestiaCpPackage(
            name,
            HestiaCpQuantity.BytesFromMegabytes(wire.DiskQuota),
            HestiaCpQuantity.BytesFromMegabytes(wire.BandwidthQuota),
            HestiaCpQuantity.CountFrom(wire.WebDomains),
            HestiaCpQuantity.CountFrom(wire.MailAccounts),
            HestiaCpQuantity.CountFrom(wire.Databases));
    }
}
