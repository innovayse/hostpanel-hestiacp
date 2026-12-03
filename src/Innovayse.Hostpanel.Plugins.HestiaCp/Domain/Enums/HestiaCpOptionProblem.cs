namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

/// <summary>Which product option of an order the plugin cannot use.</summary>
public enum HestiaCpOptionProblem
{
    /// <summary>Every option is absent or well formed.</summary>
    None = 0,

    /// <summary>The IP address option is not a dotted IPv4 address.</summary>
    IpAddress = 1,

    /// <summary>The shell option is not the name of a shell.</summary>
    Shell = 2,

    /// <summary>The Let's Encrypt option is not a yes or no value.</summary>
    LetsEncrypt = 3,
}
