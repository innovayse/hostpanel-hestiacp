using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;

/// <summary>
/// One package as HestiaCP prints it in <c>v-list-user-packages</c>. HestiaCP prints every value as text, and a limit
/// it does not set as <c>unlimited</c>; members the plugin does not read are ignored.
/// </summary>
internal sealed record HestiaCpPackageWire
{
    /// <summary>Gets the disk quota in megabytes, or <c>unlimited</c>.</summary>
    [JsonPropertyName("DISK_QUOTA")]
    public string? DiskQuota { get; init; }

    /// <summary>Gets the traffic quota in megabytes, or <c>unlimited</c>.</summary>
    [JsonPropertyName("BANDWIDTH")]
    public string? BandwidthQuota { get; init; }

    /// <summary>Gets the number of web domains allowed, or <c>unlimited</c>.</summary>
    [JsonPropertyName("WEB_DOMAINS")]
    public string? WebDomains { get; init; }

    /// <summary>Gets the number of mail accounts allowed, or <c>unlimited</c>.</summary>
    [JsonPropertyName("MAIL_ACCOUNTS")]
    public string? MailAccounts { get; init; }

    /// <summary>Gets the number of databases allowed, or <c>unlimited</c>.</summary>
    [JsonPropertyName("DATABASES")]
    public string? Databases { get; init; }
}
