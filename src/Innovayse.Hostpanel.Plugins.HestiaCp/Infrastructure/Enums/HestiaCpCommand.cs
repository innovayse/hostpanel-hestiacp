namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Enums;

/// <summary>
/// The HestiaCP commands the plugin runs. The wire name of each is in <see cref="HestiaCpCommandNames"/>.
/// </summary>
internal enum HestiaCpCommand
{
    /// <summary>Creates a user.</summary>
    AddUser = 1,

    /// <summary>Adds a domain to a user: the web domain, and the DNS zone and mail domain where the server has them.</summary>
    AddDomain = 2,

    /// <summary>Suspends a user.</summary>
    SuspendUser = 3,

    /// <summary>Re-activates a user.</summary>
    UnsuspendUser = 4,

    /// <summary>Deletes a user.</summary>
    DeleteUser = 5,

    /// <summary>Moves a user to another package.</summary>
    ChangeUserPackage = 6,

    /// <summary>Sets the password of a user.</summary>
    ChangeUserPassword = 7,

    /// <summary>Reads one user.</summary>
    ListUser = 8,

    /// <summary>Reads every user.</summary>
    ListUsers = 9,

    /// <summary>Reads the web domains of a user.</summary>
    ListWebDomains = 10,

    /// <summary>Reads the packages of the server.</summary>
    ListUserPackages = 11,

    /// <summary>Reads the panel configuration, which carries the version.</summary>
    ListSysConfig = 12,
}
