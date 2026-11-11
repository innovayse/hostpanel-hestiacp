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
}
