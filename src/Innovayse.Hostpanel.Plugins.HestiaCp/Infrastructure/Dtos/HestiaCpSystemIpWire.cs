using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;

/// <summary>
/// One address as HestiaCP prints it in <c>v-list-sys-ips</c>: every value as text; members the plugin does not read are
/// ignored.
/// </summary>
internal sealed record HestiaCpSystemIpWire
{
    /// <summary>Gets the user that owns the address.</summary>
    [JsonPropertyName("OWNER")]
    public string? Owner { get; init; }

    /// <summary>Gets <c>shared</c> or <c>dedicated</c>.</summary>
    [JsonPropertyName("STATUS")]
    public string? Status { get; init; }

    /// <summary>Gets the public address the address is translated to, empty when there is none.</summary>
    [JsonPropertyName("NAT")]
    public string? Nat { get; init; }
}
