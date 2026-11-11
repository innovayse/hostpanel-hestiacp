using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;

/// <summary>
/// The panel configuration as HestiaCP prints it in <c>v-list-sys-config</c>; only the version is read.
/// </summary>
internal sealed record HestiaCpSysConfigWire
{
    /// <summary>Gets the panel's version, for example <c>1.8.12</c>.</summary>
    [JsonPropertyName("VERSION")]
    public string? Version { get; init; }
}
