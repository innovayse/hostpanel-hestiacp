using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// The fake HestiaCP: an HTTP handler that holds users, domains and packages in memory and answers the commands the
/// plugin sends the way the panel's API does (a return code for <c>returncode=yes</c>, JSON for a list command, text
/// for a failed list command). It is the outside boundary, so it is faked; everything of the plugin runs for real
/// against it. The return codes are written as numbers here on purpose: the tests then check the plugin's own enum
/// against the numbers the panel sends.
/// </summary>
internal sealed partial class FakeHestiaPanel : HttpMessageHandler
{
    /// <summary>The access key the fake accepts, in the shape the panel reads (20 and 40 characters). Synthetic.</summary>
    public const string AccessKey = "KEYID123456789012345:synthetic-secret-value-0123456789abcdefg";

    /// <summary>A well formed access key the fake does not know, so it answers HTTP 401. Synthetic.</summary>
    public const string WrongAccessKey = "OTHERID1234567890123:wrong-secret-value-0123456789abcdefghijk";

    /// <summary>The user name of the panel administrator the fake starts with.</summary>
    public const string AdministratorName = "admin";

    /// <summary>The return code of a command that worked.</summary>
    private const int Ok = 0;

    /// <summary>The return code of an invalid argument.</summary>
    private const int InvalidObject = 2;

    /// <summary>The return code of an object that does not exist.</summary>
    private const int NotExist = 3;

    /// <summary>The return code of an object that already exists.</summary>
    private const int Exists = 4;

    /// <summary>The return code of an object that is already suspended.</summary>
    private const int AlreadySuspended = 5;

    /// <summary>The return code of an object that is already active.</summary>
    private const int AlreadyUnsuspended = 6;

    /// <summary>The return code of a rejected password.</summary>
    private const int PasswordRejected = 9;

    /// <summary>The shortest password the fake accepts.</summary>
    private const int MinimumPasswordLength = 8;

    /// <summary>The return code of a command the key may not run, or of an address a user may not host on.</summary>
    private const int Forbidden = 10;

    /// <summary>The users of the fake, by name.</summary>
    private readonly Dictionary<string, FakeHestiaUser> _users = new(StringComparer.Ordinal);

    /// <summary>The package names the fake has.</summary>
    private readonly HashSet<string> _packages = new(StringComparer.Ordinal) { "default", "premium" };

    /// <summary>The printed limits of the packages that have any, by package name.</summary>
    private readonly Dictionary<string, Dictionary<string, string>> _packageLimits = new(StringComparer.Ordinal);

    /// <summary>The system shells the fake lists, by base name.</summary>
    private readonly HashSet<string> _shells = new(StringComparer.Ordinal) { "bash", "nologin", "sh" };

    /// <summary>The server addresses of the fake, by address.</summary>
    private readonly Dictionary<string, FakeHestiaIp> _ips = new(StringComparer.Ordinal)
    {
        ["192.0.2.10"] = new FakeHestiaIp { Owner = AdministratorName },
    };

    /// <summary>Initializes the fake with the administrator, two packages, one shared address and three shells.</summary>
    public FakeHestiaPanel()
    {
        _users[AdministratorName] = new FakeHestiaUser
        {
            Role = "admin",
            Package = "default",
            Email = "admin@panel.example.test",
        };
    }

    /// <summary>Gets every command received, in order.</summary>
    public List<RecordedCommand> Commands { get; } = [];

    /// <summary>Gets the domains queued for a Let's Encrypt certificate, as <c>user/domain</c>, in order.</summary>
    public List<string> ScheduledCertificates { get; } = [];

    /// <summary>Gets the server address each web domain was added on, by domain; empty for the user's default.</summary>
    public Dictionary<string, string> DomainAddresses { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the body of the answer to every request when <see cref="ForcedStatus"/> is set; the default is a
    /// text no return code is made of.
    /// </summary>
    public string ForcedStatusBody { get; set; } = "unavailable";

    /// <summary>
    /// Gets or sets the HTTP status a failed list command is answered with; the default is 400, as the panel answers.
    /// </summary>
    public HttpStatusCode ForcedFailedListStatus { get; set; } = HttpStatusCode.BadRequest;

    /// <summary>
    /// Gets or sets an HTTP status the fake answers to every request instead of working, or
    /// <see langword="null"/> for normal behaviour.
    /// </summary>
    public HttpStatusCode? ForcedStatus { get; set; }

    /// <summary>
    /// Gets or sets the version the fake reports in its configuration; empty for a panel that prints none.
    /// </summary>
    public string Version { get; set; } = "1.8.12";

    /// <summary>
    /// Gets or sets the number of bytes of a streamed answer that states no length, sent to every authenticated request
    /// instead of working, or <see langword="null"/> for normal behaviour.
    /// </summary>
    public long? StreamedBodyBytes { get; set; }

    /// <summary>
    /// Gets or sets a body the fake answers to every authenticated request instead of working, or
    /// <see langword="null"/> for normal behaviour.
    /// </summary>
    public string? ForcedBody { get; set; }

    /// <summary>
    /// Gets the return code the fake answers to a command, by command name, instead of running it. Nothing changes in
    /// the fake for such a command.
    /// </summary>
    public Dictionary<string, int> ForcedCodes { get; } = [];

    /// <summary>
    /// Gets or sets an exception the fake throws for every request, as a refused connection would, or
    /// <see langword="null"/> for normal behaviour.
    /// </summary>
    public Exception? Failure { get; set; }

    /// <summary>
    /// Gets or sets a command name and the source to cancel when the fake receives that command, to cancel a call in
    /// the middle of its work, or <see langword="null"/> for none.
    /// </summary>
    public (string Command, CancellationTokenSource Source)? CancelOnCommand { get; set; }

    /// <summary>Gets or sets a value indicating whether <c>v-add-domain</c> refuses every domain.</summary>
    public bool RefuseDomains { get; set; }

    /// <summary>Adds a user to the fake.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="package">The package the user is on.</param>
    /// <param name="domain">The web domain the user holds, or <see langword="null"/> for none.</param>
    /// <returns>The user, so the test can adjust it.</returns>
    public FakeHestiaUser AddUser(string name, string package = "default", string? domain = null)
    {
        var user = new FakeHestiaUser
        {
            Package = package,
            Email = name + "@client.example.test",
            Password = "Initial-Pass-1",
        };
        if (domain is not null)
        {
            user.Domains.Add(domain);
        }

        _users[name] = user;
        return user;
    }

    /// <summary>Adds a server address to the fake.</summary>
    /// <param name="address">The address.</param>
    /// <param name="owner">The user that owns it.</param>
    /// <param name="dedicated">Whether it is dedicated to its owner.</param>
    /// <param name="nat">The public address it is translated to, or <see langword="null"/> for none.</param>
    public void AddIp(string address, string owner = AdministratorName, bool dedicated = false, string? nat = null)
    {
        _ips[address] = new FakeHestiaIp { Owner = owner, Dedicated = dedicated, Nat = nat ?? string.Empty };
    }

    /// <summary>Sets the limits the fake prints for a package, as an administrator editing it would.</summary>
    /// <param name="name">The package name.</param>
    /// <param name="limits">The printed members to print for it, such as <c>DISK_QUOTA</c> or <c>DATABASES</c>.</param>
    public void SetPackageLimits(string name, IReadOnlyDictionary<string, string> limits)
    {
        _packageLimits[name] = limits.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    /// <summary>Removes a package from the fake, as an administrator deleting it would.</summary>
    /// <param name="name">The package name.</param>
    public void RemovePackage(string name)
    {
        _packages.Remove(name);
    }

    /// <summary>Reads a user of the fake.</summary>
    /// <param name="name">The user name.</param>
    /// <returns>The user, or <see langword="null"/> when there is none.</returns>
    public FakeHestiaUser? FindUser(string name)
    {
        return _users.GetValueOrDefault(name);
    }

    /// <summary>A valid user name: lower case letters, digits, dash and underscore, starting with a letter.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z][a-z0-9_-]{0,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex UserNamePattern();

    /// <summary>
    /// Answers a request from the in-memory panel and records it. The answer names its request, as the answer of a
    /// real handler does, so the plugin can check where it came from.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The panel's answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await AnswerAsync(request, cancellationToken);
        response.RequestMessage = request;
        return response;
    }

    /// <summary>Works out the panel's answer to a request and records the request.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The panel's answer, without its request.</returns>
    private async Task<HttpResponseMessage> AnswerAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var form = HttpUtility.ParseQueryString(body);
        var arguments = new List<string>();
        for (var index = 1; form["arg" + index] is { } value; index++)
        {
            arguments.Add(value);
        }

        var command = form["cmd"] ?? string.Empty;
        var returnCodeOnly = form["returncode"] == "yes";
        Commands.Add(new RecordedCommand(request.RequestUri!, command, arguments, returnCodeOnly, form["hash"], body));

        if (CancelOnCommand is { } trigger && trigger.Command == command)
        {
            await trigger.Source.CancelAsync();
        }

        if (Failure is not null)
        {
            throw Failure;
        }

        if (ForcedStatus is { } status)
        {
            return Reply(status, ForcedStatusBody);
        }

        if (form["hash"] != AccessKey)
        {
            return Reply(HttpStatusCode.Unauthorized, "Error: authentication failed");
        }

        if (StreamedBodyBytes is { } streamed)
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnknownLengthContent(streamed) };
        }

        if (ForcedBody is { } forcedBody)
        {
            return Reply(HttpStatusCode.OK, forcedBody);
        }

        var (code, json) = ForcedCodes.TryGetValue(command, out var forced) ? (forced, null) : Execute(
            command, arguments);
        if (returnCodeOnly)
        {
            return Reply(HttpStatusCode.OK, code.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // A failed list command answers HTTP 400 with a text body and no code, as the panel does.
        return code == Ok && json is not null
            ? Reply(HttpStatusCode.OK, json)
            : Reply(ForcedFailedListStatus, "Error: the command failed");
    }

    /// <summary>Builds a plain text response.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The body.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Reply(HttpStatusCode status, string text)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(text) };
    }

    /// <summary>Runs one command against the in-memory state.</summary>
    /// <param name="command">The command name.</param>
    /// <param name="args">The arguments in order.</param>
    /// <returns>The return code and, for a list command that worked, the JSON.</returns>
    private (int Code, string? Json) Execute(string command, IReadOnlyList<string> args)
    {
        return command switch
        {
            "v-add-user" => (AddUserCommand(args), null),
            "v-add-domain" => (AddDomainCommand(args), null),
            "v-suspend-user" => (SetSuspended(args[0], suspended: true), null),
            "v-unsuspend-user" => (SetSuspended(args[0], suspended: false), null),
            "v-delete-user" => (DeleteUserCommand(args[0]), null),
            "v-change-user-package" => (ChangePackageCommand(args[0], args[1]), null),
            "v-change-user-password" => (ChangePasswordCommand(args[0], args[1]), null),
            "v-list-user" => ListUserCommand(args[0]),
            "v-list-users" => (Ok, Serialize(_users.ToDictionary(pair => pair.Key, pair => UserObject(pair.Value)))),
            "v-list-web-domains" => ListDomainsCommand(args[0]),
            "v-list-user-packages" => (
                Ok, Serialize(_packages.ToDictionary(name => name, PackageObject))),
            "v-list-sys-ips" => (
                Ok, Serialize(_ips.ToDictionary(pair => pair.Key, pair => IpObject(pair.Value)))),
            "v-list-sys-shells" => (Ok, Serialize(_shells.Order(StringComparer.Ordinal).ToList())),
            "v-change-user-shell" => (ChangeShellCommand(args[0], args[1]), null),
            "v-schedule-letsencrypt-domain" => (ScheduleCertificateCommand(args[0], args[1]), null),
            "v-list-sys-config" => (
                Ok,
                Serialize(
                    new Dictionary<string,
                    Dictionary<string,
                    string>> { ["config"] = new() { ["VERSION"] = Version } })),
            _ => (InvalidObject, null),
        };
    }

    /// <summary>Runs <c>v-add-user</c>.</summary>
    /// <param name="args">The user name, password, e-mail address, package and optionally the name.</param>
    /// <returns>The return code.</returns>
    private int AddUserCommand(IReadOnlyList<string> args)
    {
        if (!UserNamePattern().IsMatch(args[0]))
        {
            return InvalidObject;
        }

        if (_users.ContainsKey(args[0]))
        {
            return Exists;
        }

        if (!_packages.Contains(args[3]))
        {
            return NotExist;
        }

        _users[args[0]] = new FakeHestiaUser { Password = args[1], Email = args[2], Package = args[3] };
        return Ok;
    }

    /// <summary>Runs <c>v-add-domain</c>.</summary>
    /// <param name="args">The user name and the domain.</param>
    /// <returns>The return code.</returns>
    private int AddDomainCommand(IReadOnlyList<string> args)
    {
        if (RefuseDomains)
        {
            return InvalidObject;
        }

        if (!_users.TryGetValue(args[0], out var user))
        {
            return NotExist;
        }

        if (_users.Values.Any(other => other.Domains.Contains(args[1])))
        {
            return Exists;
        }

        if (args.Count > 2)
        {
            if (!_ips.TryGetValue(args[2], out var ip) && _ips.Values.All(other => other.Nat != args[2]))
            {
                return NotExist;
            }

            if (ip is { Dedicated: true } && ip.Owner != args[0])
            {
                return Forbidden;
            }

            DomainAddresses[args[1]] = args[2];
        }

        user.Domains.Add(args[1]);
        return Ok;
    }

    /// <summary>Runs <c>v-change-user-shell</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="shell">The base name of the shell.</param>
    /// <returns>The return code.</returns>
    private int ChangeShellCommand(string name, string shell)
    {
        if (!_users.TryGetValue(name, out var user))
        {
            return NotExist;
        }

        if (!_shells.Contains(shell))
        {
            return InvalidObject;
        }

        user.Shell = shell;
        return Ok;
    }

    /// <summary>Runs <c>v-schedule-letsencrypt-domain</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="domain">The web domain.</param>
    /// <returns>The return code.</returns>
    private int ScheduleCertificateCommand(string name, string domain)
    {
        if (!_users.TryGetValue(name, out var user) || !user.Domains.Contains(domain))
        {
            return NotExist;
        }

        ScheduledCertificates.Add(name + "/" + domain);
        return Ok;
    }

    /// <summary>Runs <c>v-suspend-user</c> and <c>v-unsuspend-user</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="suspended">The wanted state.</param>
    /// <returns>The return code.</returns>
    private int SetSuspended(string name, bool suspended)
    {
        if (!_users.TryGetValue(name, out var user))
        {
            return NotExist;
        }

        if (user.Suspended == suspended)
        {
            return suspended ? AlreadySuspended : AlreadyUnsuspended;
        }

        user.Suspended = suspended;
        return Ok;
    }

    /// <summary>Runs <c>v-delete-user</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <returns>The return code.</returns>
    private int DeleteUserCommand(string name)
    {
        if (!_users.ContainsKey(name))
        {
            return NotExist;
        }

        _users.Remove(name);
        return Ok;
    }

    /// <summary>Runs <c>v-change-user-package</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="package">The new package.</param>
    /// <returns>The return code.</returns>
    private int ChangePackageCommand(string name, string package)
    {
        if (!_users.TryGetValue(name, out var user) || !_packages.Contains(package))
        {
            return NotExist;
        }

        user.Package = package;
        return Ok;
    }

    /// <summary>Runs <c>v-change-user-password</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="password">The new password.</param>
    /// <returns>The return code.</returns>
    private int ChangePasswordCommand(string name, string password)
    {
        if (!_users.TryGetValue(name, out var user))
        {
            return NotExist;
        }

        if (password.Length < MinimumPasswordLength)
        {
            return PasswordRejected;
        }

        user.Password = password;
        return Ok;
    }

    /// <summary>Runs <c>v-list-user</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <returns>The return code and the JSON of the one user.</returns>
    private (int Code, string? Json) ListUserCommand(string name)
    {
        return _users.TryGetValue(name, out var user)
            ? (Ok, Serialize(new Dictionary<string, Dictionary<string, string>> { [name] = UserObject(user) }))
            : (NotExist, null);
    }

    /// <summary>Runs <c>v-list-web-domains</c>.</summary>
    /// <param name="name">The user name.</param>
    /// <returns>The return code and the JSON of the user's domains.</returns>
    private (int Code, string? Json) ListDomainsCommand(string name)
    {
        return _users.TryGetValue(name, out var user)
            ? (
                Ok,
                Serialize(
                    user.Domains.ToDictionary(
                        domain => domain, _ => new Dictionary<string, string> { ["IP"] = "192.0.2.10" })))
            : (NotExist, null);
    }

    /// <summary>Prints a user the way <c>v-list-user</c> does: every value as text.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The printed members the plugin reads, and one it does not.</returns>
    private static Dictionary<string, string> UserObject(FakeHestiaUser user)
    {
        return new Dictionary<string, string>
        {
            ["PACKAGE"] = user.Package,
            ["SUSPENDED"] = user.Suspended ? "yes" : "no",
            ["ROLE"] = user.Role,
            ["U_DISK"] = user.DiskUsed,
            ["DISK_QUOTA"] = user.DiskQuota,
            ["U_BANDWIDTH"] = user.BandwidthUsed,
            ["BANDWIDTH"] = user.BandwidthQuota,
            ["U_WEB_DOMAINS"] = user.WebDomainsUsed,
            ["WEB_DOMAINS"] = user.WebDomainsQuota,
            ["U_MAIL_ACCOUNTS"] = user.MailAccountsUsed,
            ["MAIL_ACCOUNTS"] = user.MailAccountsQuota,
            ["U_DATABASES"] = user.DatabasesUsed,
            ["DATABASES"] = user.DatabasesQuota,
            ["CONTACT"] = user.Email,
            ["SHELL"] = user.Shell,
        };
    }

    /// <summary>Prints a server address the way <c>v-list-sys-ips</c> does: every value as text.</summary>
    /// <param name="ip">The address.</param>
    /// <returns>The printed members the plugin reads.</returns>
    private static Dictionary<string, string> IpObject(FakeHestiaIp ip)
    {
        return new Dictionary<string, string>
        {
            ["OWNER"] = ip.Owner,
            ["STATUS"] = ip.Dedicated ? "dedicated" : "shared",
            ["NAT"] = ip.Nat,
            ["INTERFACE"] = "eth0",
        };
    }

    /// <summary>
    /// Prints a package the way <c>v-list-user-packages</c> does: every value as text, a limit that is not set as
    /// <c>unlimited</c>, and a member the plugin does not read.
    /// </summary>
    /// <param name="name">The package name.</param>
    /// <returns>The printed members.</returns>
    private Dictionary<string, string> PackageObject(string name)
    {
        var printed = new Dictionary<string, string>
        {
            ["WEB_TEMPLATE"] = "default",
            ["DISK_QUOTA"] = "unlimited",
            ["BANDWIDTH"] = "unlimited",
            ["WEB_DOMAINS"] = "unlimited",
            ["MAIL_ACCOUNTS"] = "unlimited",
            ["DATABASES"] = "unlimited",
        };
        if (_packageLimits.TryGetValue(name, out var limits))
        {
            foreach (var (member, value) in limits)
            {
                printed[member] = value;
            }
        }

        return printed;
    }

    /// <summary>Writes a value as JSON.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON text.</returns>
    private static string Serialize(object value)
    {
        return JsonSerializer.Serialize(value);
    }
}
