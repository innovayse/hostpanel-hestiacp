using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;

/// <summary>
/// One user as HestiaCP prints it in <c>v-list-user</c> and <c>v-list-users</c>. HestiaCP prints every value as text;
/// members the plugin does not read are ignored.
/// </summary>
internal sealed record HestiaCpUserWire
{
    /// <summary>Gets the name of the user's package.</summary>
    [JsonPropertyName("PACKAGE")]
    public string? Package { get; init; }

    /// <summary>Gets <c>yes</c> when the user is suspended, otherwise <c>no</c>.</summary>
    [JsonPropertyName("SUSPENDED")]
    public string? Suspended { get; init; }

    /// <summary>Gets the user's role, <c>admin</c> for a panel administrator. Missing on older panels.</summary>
    [JsonPropertyName("ROLE")]
    public string? Role { get; init; }

    /// <summary>Gets the disk space in use, in megabytes.</summary>
    [JsonPropertyName("U_DISK")]
    public string? DiskUsed { get; init; }

    /// <summary>Gets the disk quota in megabytes, or <c>unlimited</c>.</summary>
    [JsonPropertyName("DISK_QUOTA")]
    public string? DiskQuota { get; init; }

    /// <summary>Gets the traffic used, in megabytes.</summary>
    [JsonPropertyName("U_BANDWIDTH")]
    public string? BandwidthUsed { get; init; }

    /// <summary>Gets the traffic quota in megabytes, or <c>unlimited</c>.</summary>
    [JsonPropertyName("BANDWIDTH")]
    public string? BandwidthQuota { get; init; }

    /// <summary>Gets the number of web domains in use.</summary>
    [JsonPropertyName("U_WEB_DOMAINS")]
    public string? WebDomainsUsed { get; init; }

    /// <summary>Gets the number of web domains allowed, or <c>unlimited</c>.</summary>
    [JsonPropertyName("WEB_DOMAINS")]
    public string? WebDomainsQuota { get; init; }

    /// <summary>Gets the number of mail accounts in use.</summary>
    [JsonPropertyName("U_MAIL_ACCOUNTS")]
    public string? MailAccountsUsed { get; init; }

    /// <summary>Gets the number of mail accounts allowed, or <c>unlimited</c>.</summary>
    [JsonPropertyName("MAIL_ACCOUNTS")]
    public string? MailAccountsQuota { get; init; }

    /// <summary>Gets the number of databases in use.</summary>
    [JsonPropertyName("U_DATABASES")]
    public string? DatabasesUsed { get; init; }

    /// <summary>Gets the number of databases allowed, or <c>unlimited</c>.</summary>
    [JsonPropertyName("DATABASES")]
    public string? DatabasesQuota { get; init; }

    /// <summary>Gets the base name of the user's system shell, such as <c>nologin</c> or <c>bash</c>.</summary>
    [JsonPropertyName("SHELL")]
    public string? Shell { get; init; }
}
