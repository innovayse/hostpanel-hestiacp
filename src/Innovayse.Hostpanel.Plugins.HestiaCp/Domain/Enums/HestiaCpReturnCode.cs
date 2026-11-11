namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

/// <summary>
/// The answer of one HestiaCP command. The values up to <see cref="ApiAccessDenied"/> are HestiaCP's own return codes and
/// keep their numbers, because the panel sends the number; the two values from 1000 are assigned by this plugin for an
/// answer that carries no HestiaCP code.
/// </summary>
public enum HestiaCpReturnCode
{
    /// <summary>The command succeeded.</summary>
    Ok = 0,

    /// <summary>Not enough arguments were provided.</summary>
    InvalidArguments = 1,

    /// <summary>An object or an argument is not valid, for example a badly formed user name or e-mail address.</summary>
    InvalidObject = 2,

    /// <summary>The object does not exist.</summary>
    NotExist = 3,

    /// <summary>The object already exists.</summary>
    Exists = 4,

    /// <summary>The object is already suspended.</summary>
    Suspended = 5,

    /// <summary>The object is already active.</summary>
    Unsuspended = 6,

    /// <summary>The object cannot be deleted because another object uses it.</summary>
    InUse = 7,

    /// <summary>The object cannot be created because of the limits of the hosting package.</summary>
    LimitReached = 8,

    /// <summary>The password is wrong or is refused by the panel.</summary>
    Password = 9,

    /// <summary>The user the key belongs to may not access the object.</summary>
    Forbidden = 10,

    /// <summary>The subsystem is disabled.</summary>
    Disabled = 11,

    /// <summary>The configuration is broken.</summary>
    ParsingFailed = 12,

    /// <summary>There is not enough disk space to complete the action.</summary>
    DiskFull = 13,

    /// <summary>The server is too busy to complete the action.</summary>
    ServerBusy = 14,

    /// <summary>The connection failed: the host is unreachable.</summary>
    ConnectionFailed = 15,

    /// <summary>The FTP server is not responding.</summary>
    FtpDown = 16,

    /// <summary>The database server is not responding.</summary>
    DatabaseDown = 17,

    /// <summary>The round robin database tool failed to update.</summary>
    RrdFailed = 18,

    /// <summary>An update operation failed.</summary>
    UpdateFailed = 19,

    /// <summary>A service restart failed.</summary>
    RestartFailed = 20,

    /// <summary>The API has been disabled on the panel.</summary>
    ApiDisabled = 21,

    /// <summary>The panel refused the API call from this address or with this key.</summary>
    ApiAccessDenied = 22,

    /// <summary>The panel answered a number that is not one of its documented return codes. Assigned by this plugin.</summary>
    Unrecognized = 1000,

    /// <summary>The panel rejected the access key before any command ran (HTTP 401 or 403), or no key was saved. Assigned by this plugin.</summary>
    AccessKeyRejected = 1001,
}
