namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>One package of a HestiaCP server, with the limits the panel prints for it.</summary>
/// <param name="Name">The package name exactly as the panel knows it.</param>
/// <param name="DiskLimitBytes">The disk quota, or <see langword="null"/> when unlimited or not reported.</param>
/// <param name="BandwidthLimitBytes">
/// The traffic quota, or <see langword="null"/> when unlimited or not reported.
/// </param>
/// <param name="DomainsLimit">
/// The number of web domains allowed, or <see langword="null"/> when unlimited or not reported.
/// </param>
/// <param name="MailboxesLimit">
/// The number of mail accounts allowed, or <see langword="null"/> when unlimited or not reported.
/// </param>
/// <param name="DatabasesLimit">
/// The number of databases allowed, or <see langword="null"/> when unlimited or not reported.
/// </param>
public sealed record HestiaCpPackage(
    string Name,
    long? DiskLimitBytes,
    long? BandwidthLimitBytes,
    int? DomainsLimit,
    int? MailboxesLimit,
    int? DatabasesLimit);
