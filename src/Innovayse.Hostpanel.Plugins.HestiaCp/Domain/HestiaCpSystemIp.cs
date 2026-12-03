namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>One IP address of the server, as <c>v-list-sys-ips</c> prints it.</summary>
/// <param name="Address">The address.</param>
/// <param name="Owner">The user that owns it, or <see langword="null"/> when the panel names none.</param>
/// <param name="IsDedicated">Whether the address is dedicated to its owner rather than shared.</param>
/// <param name="NatAddress">The public address it is translated to, or <see langword="null"/> when there is none.</param>
public sealed record HestiaCpSystemIp(string Address, string? Owner, bool IsDedicated, string? NatAddress)
{
    /// <summary>Tells whether a value names this address, directly or by its translated address.</summary>
    /// <param name="value">The address a product asks for.</param>
    /// <returns><see langword="true"/> when the panel resolves <paramref name="value"/> to this address.</returns>
    public bool Matches(string value)
    {
        return string.Equals(Address, value, StringComparison.Ordinal)
            || (NatAddress is not null && string.Equals(NatAddress, value, StringComparison.Ordinal));
    }

    /// <summary>
    /// Tells whether a user may host a domain on this address: the panel refuses a dedicated address to every user but
    /// its owner.
    /// </summary>
    /// <param name="userName">The user.</param>
    /// <returns><see langword="true"/> for a shared address or one the user owns.</returns>
    public bool IsUsableBy(string userName)
    {
        return !IsDedicated || string.Equals(Owner, userName, StringComparison.Ordinal);
    }
}
