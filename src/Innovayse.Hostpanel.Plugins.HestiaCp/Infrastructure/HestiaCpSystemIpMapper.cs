using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;

/// <summary>Maps the wire shape of a HestiaCP server address to the Domain type, in the one place that does it.</summary>
internal static class HestiaCpSystemIpMapper
{
    /// <summary>The <c>STATUS</c> value of an address that belongs to one user.</summary>
    private const string DedicatedStatus = "dedicated";

    /// <summary>Maps one address.</summary>
    /// <param name="address">The address, which HestiaCP gives as the key of the object.</param>
    /// <param name="wire">The address as printed.</param>
    /// <returns>The address.</returns>
    public static HestiaCpSystemIp ToSystemIp(string address, HestiaCpSystemIpWire wire)
    {
        return new HestiaCpSystemIp(
            address,
            string.IsNullOrWhiteSpace(wire.Owner) ? null : wire.Owner,
            string.Equals(wire.Status, DedicatedStatus, StringComparison.OrdinalIgnoreCase),
            string.IsNullOrWhiteSpace(wire.Nat) ? null : wire.Nat);
    }
}
