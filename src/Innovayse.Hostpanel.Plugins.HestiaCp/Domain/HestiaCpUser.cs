namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>One user of a HestiaCP server: the hosting account the plugin manages.</summary>
/// <param name="Name">The user name; it is also the account reference the host stores.</param>
/// <param name="Package">The package the user is on, or <see langword="null"/> when the panel does not say.</param>
/// <param name="IsSuspended">Whether the user is suspended.</param>
/// <param name="IsAdministrator">Whether the user is a panel administrator rather than a hosting account.</param>
/// <param name="DiskUsedBytes">The disk space in use, or <see langword="null"/> when not reported.</param>
/// <param name="DiskLimitBytes">The disk quota, or <see langword="null"/> when unlimited or not reported.</param>
/// <param name="BandwidthUsedBytes">The traffic used, or <see langword="null"/> when not reported.</param>
/// <param name="BandwidthLimitBytes">
/// The traffic quota, or <see langword="null"/> when unlimited or not reported.
/// </param>
public sealed record HestiaCpUser(
    string Name,
    string? Package,
    bool IsSuspended,
    bool IsAdministrator,
    long? DiskUsedBytes,
    long? DiskLimitBytes,
    long? BandwidthUsedBytes,
    long? BandwidthLimitBytes);
