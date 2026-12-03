namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>A server address held by the fake panel.</summary>
internal sealed class FakeHestiaIp
{
    /// <summary>Gets or sets the user that owns the address.</summary>
    public string Owner { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the address is dedicated to its owner.</summary>
    public bool Dedicated { get; set; }

    /// <summary>Gets or sets the public address it is translated to, empty for none.</summary>
    public string Nat { get; set; } = string.Empty;
}
