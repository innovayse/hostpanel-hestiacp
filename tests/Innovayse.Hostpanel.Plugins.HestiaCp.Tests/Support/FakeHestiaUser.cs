namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>A user held by the fake panel.</summary>
internal sealed class FakeHestiaUser
{
    /// <summary>Gets or sets the password the user was given.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>Gets or sets the e-mail address the user was created with.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets the name of the user's package.</summary>
    public string Package { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the user is suspended.</summary>
    public bool Suspended { get; set; }

    /// <summary>Gets or sets the role, <c>admin</c> or <c>user</c>.</summary>
    public string Role { get; set; } = "user";

    /// <summary>Gets or sets the printed disk usage in megabytes.</summary>
    public string DiskUsed { get; set; } = "0";

    /// <summary>Gets or sets the printed disk quota in megabytes, or <c>unlimited</c>.</summary>
    public string DiskQuota { get; set; } = "unlimited";

    /// <summary>Gets or sets the printed traffic used in megabytes.</summary>
    public string BandwidthUsed { get; set; } = "0";

    /// <summary>Gets or sets the printed traffic quota in megabytes, or <c>unlimited</c>.</summary>
    public string BandwidthQuota { get; set; } = "unlimited";

    /// <summary>Gets or sets the printed number of web domains in use.</summary>
    public string WebDomainsUsed { get; set; } = "0";

    /// <summary>Gets or sets the printed number of web domains allowed, or <c>unlimited</c>.</summary>
    public string WebDomainsQuota { get; set; } = "unlimited";

    /// <summary>Gets or sets the printed number of mail accounts in use.</summary>
    public string MailAccountsUsed { get; set; } = "0";

    /// <summary>Gets or sets the printed number of mail accounts allowed, or <c>unlimited</c>.</summary>
    public string MailAccountsQuota { get; set; } = "unlimited";

    /// <summary>Gets or sets the printed number of databases in use.</summary>
    public string DatabasesUsed { get; set; } = "0";

    /// <summary>Gets or sets the printed number of databases allowed, or <c>unlimited</c>.</summary>
    public string DatabasesQuota { get; set; } = "unlimited";

    /// <summary>Gets or sets the base name of the user's system shell.</summary>
    public string Shell { get; set; } = "nologin";

    /// <summary>Gets the web domains of the user.</summary>
    public List<string> Domains { get; } = [];
}
