using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;

/// <summary>
/// Talks to the HestiaCP API: one form POST to <c>/api/</c> per command, authenticated by the access key in the
/// <c>hash</c> field. Every request is built on a client from the host's transport and is sent once; the transport
/// never repeats a request, and neither does this class.
/// </summary>
/// <remarks>
/// A command that returns nothing is sent with <c>returncode=yes</c>, so the answer is the return code alone. A list
/// command is sent without it, so the answer is the JSON; a body that is not JSON means the command failed, and the
/// same command is then asked again for its return code (a read, so repeating it is safe).
/// </remarks>
internal sealed class HestiaCpApiClient : IHestiaCpApi
{
    /// <summary>The form field that carries the access key.</summary>
    private const string HashField = "hash";

    /// <summary>The form field that asks for the return code only.</summary>
    private const string ReturnCodeField = "returncode";

    /// <summary>The value of <see cref="ReturnCodeField"/> that switches it on.</summary>
    private const string ReturnCodeYes = "yes";

    /// <summary>The form field that carries the command name.</summary>
    private const string CommandField = "cmd";

    /// <summary>The prefix of the numbered argument fields, <c>arg1</c>, <c>arg2</c> and so on.</summary>
    private const string ArgumentFieldPrefix = "arg";

    /// <summary>
    /// The most bytes of one answer the client reads: 16 MiB, far above a listing of thousands of users, so a server
    /// that streams on cannot fill memory.
    /// </summary>
    internal const int MaxResponseBytes = 16 * 1024 * 1024;

    /// <summary>The most bytes read of the body of an error status, which is a return code and so a few digits.</summary>
    private const int MaxErrorBodyBytes = 64;

    /// <summary>How long one call may take, from the request to the last byte of the answer.</summary>
    internal static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(60);

    /// <summary>The host's transport, the only source of HTTP clients.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The bounded send and read of the SDK; its clock is the one the plugin runs on.</summary>
    private readonly PluginHttp _http;

    /// <summary>Initializes the client.</summary>
    /// <param name="transport">The host's transport, the only source of HTTP clients.</param>
    /// <param name="time">The clock the call deadlines run on.</param>
    /// <exception cref="ArgumentNullException">A dependency is <see langword="null"/>.</exception>
    public HestiaCpApiClient(IPanelTransport transport, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(time);
        _transport = transport;
        _http = new PluginHttp(time);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> AddUserAsync(
        PanelServerConnection server,
        string userName,
        string password,
        string email,
        string package,
        string? displayName,
        CancellationToken ct)
    {
        var arguments = new List<string> { userName, password, email, package };
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            arguments.Add(displayName);
        }

        return RunAsync(server, HestiaCpCommand.AddUser, arguments, ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> AddWebDomainAsync(
        PanelServerConnection server, string userName, string domain, string? ipAddress, CancellationToken ct)
    {
        IReadOnlyList<string> arguments = ipAddress is null ? [userName, domain] : [userName, domain, ipAddress];
        return RunAsync(server, HestiaCpCommand.AddDomain, arguments, ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> SuspendUserAsync(
        PanelServerConnection server, string userName, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.SuspendUser, [userName], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> UnsuspendUserAsync(
        PanelServerConnection server, string userName, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.UnsuspendUser, [userName], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> DeleteUserAsync(PanelServerConnection server, string userName, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.DeleteUser, [userName], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> ChangePackageAsync(
        PanelServerConnection server, string userName, string package, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.ChangeUserPackage, [userName, package], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> ChangePasswordAsync(
        PanelServerConnection server, string userName, string password, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.ChangeUserPassword, [userName, password], ct);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<HestiaCpUser>> GetUserAsync(
        PanelServerConnection server, string userName, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpUserWire?>>(
            server, HestiaCpCommand.ListUser, [userName, HestiaCpCommandNames.JsonFormat], ct);
        if (!reply.TryGet(out var users))
        {
            return HestiaCpReply<HestiaCpUser>.Failure(reply.Code);
        }

        // The object is keyed by the user name, and a single user was asked for.
        var entry = users.FirstOrDefault();
        return entry.Value is null
            ? throw new HestiaCpProtocolException("The user listing held no user.")
            : HestiaCpReply<HestiaCpUser>.Success(HestiaCpUserMapper.ToUser(entry.Key, entry.Value));
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<HestiaCpUser>>> ListUsersAsync(
        PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpUserWire?>>(
            server, HestiaCpCommand.ListUsers, [HestiaCpCommandNames.JsonFormat], ct);
        if (!reply.TryGet(out var entries))
        {
            return HestiaCpReply<IReadOnlyList<HestiaCpUser>>.Failure(reply.Code);
        }

        IReadOnlyList<HestiaCpUser> users = entries
            .Select(entry => entry.Value is null
                ? throw new HestiaCpProtocolException("The user listing held an empty user.")
                : HestiaCpUserMapper.ToUser(entry.Key, entry.Value))
            .ToList();
        return HestiaCpReply<IReadOnlyList<HestiaCpUser>>.Success(users);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<string>>> ListWebDomainsAsync(
        PanelServerConnection server, string userName, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, JsonElement>>(
            server, HestiaCpCommand.ListWebDomains, [userName, HestiaCpCommandNames.JsonFormat], ct);
        return KeysOf(reply);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<HestiaCpPackage>>> ListPackagesAsync(
        PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpPackageWire?>>(
            server, HestiaCpCommand.ListUserPackages, [HestiaCpCommandNames.JsonFormat], ct);
        if (!reply.TryGet(out var entries))
        {
            return HestiaCpReply<IReadOnlyList<HestiaCpPackage>>.Failure(reply.Code);
        }

        IReadOnlyList<HestiaCpPackage> packages = entries
            .Select(entry => entry.Value is null
                ? throw new HestiaCpProtocolException("The package listing held an empty package.")
                : HestiaCpPackageMapper.ToPackage(entry.Key, entry.Value))
            .ToList();
        return HestiaCpReply<IReadOnlyList<HestiaCpPackage>>.Success(packages);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<string>> GetVersionAsync(PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpSysConfigWire?>>(
            server, HestiaCpCommand.ListSysConfig, [HestiaCpCommandNames.JsonFormat], ct);
        if (!reply.TryGet(out var configs))
        {
            return HestiaCpReply<string>.Failure(reply.Code);
        }

        var version = configs.Values
            .Select(config => config?.Version)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        return HestiaCpReply<string>.Success(version ?? string.Empty);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<HestiaCpSystemIp>>> ListSystemIpsAsync(
        PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpSystemIpWire?>>(
            server, HestiaCpCommand.ListSysIps, [HestiaCpCommandNames.JsonFormat], ct);
        if (!reply.TryGet(out var entries))
        {
            return HestiaCpReply<IReadOnlyList<HestiaCpSystemIp>>.Failure(reply.Code);
        }

        IReadOnlyList<HestiaCpSystemIp> addresses = entries
            .Select(entry => entry.Value is null
                ? throw new HestiaCpProtocolException("The address listing held an empty address.")
                : HestiaCpSystemIpMapper.ToSystemIp(entry.Key, entry.Value))
            .ToList();
        return HestiaCpReply<IReadOnlyList<HestiaCpSystemIp>>.Success(addresses);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<string>>> ListShellsAsync(
        PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<List<string>>(
            server, HestiaCpCommand.ListSysShells, [HestiaCpCommandNames.JsonFormat], ct);
        return reply.TryGet(out var shells)
            ? HestiaCpReply<IReadOnlyList<string>>.Success(shells)
            : HestiaCpReply<IReadOnlyList<string>>.Failure(reply.Code);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> ChangeUserShellAsync(
        PanelServerConnection server, string userName, string shell, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.ChangeUserShell, [userName, shell], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> ScheduleLetsEncryptAsync(
        PanelServerConnection server, string userName, string domain, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.ScheduleLetsEncryptDomain, [userName, domain], ct);
    }

    /// <summary>
    /// Keeps the names of an object whose members are the things listed, as <c>v-list-web-domains</c> prints domains.
    /// </summary>
    /// <param name="reply">The parsed answer.</param>
    /// <returns>The member names in the order the panel printed them, or the failing return code.</returns>
    private static HestiaCpReply<IReadOnlyList<string>> KeysOf(HestiaCpReply<Dictionary<string, JsonElement>> reply)
    {
        return reply.TryGet(out var members)
            ? HestiaCpReply<IReadOnlyList<string>>.Success(members.Keys.ToList())
            : HestiaCpReply<IReadOnlyList<string>>.Failure(reply.Code);
    }

    /// <summary>Runs a command that returns nothing but its return code.</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="command">The command.</param>
    /// <param name="arguments">The arguments in order, secrets included.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The return code, which is an outcome of the command (see <see cref="HestiaCpReturnCodes.IsOutcome"/>).
    /// </returns>
    /// <exception cref="HestiaCpAccessRejectedException">The panel does not let the saved key in.</exception>
    /// <exception cref="HestiaCpProtocolException">
    /// The server answered an HTTP error, something that is not a number, or a return code that is not an outcome.
    /// </exception>
    /// <exception cref="HestiaCpServerSettingException">The saved host or port cannot name a panel.</exception>
    private async Task<HestiaCpReturnCode> RunAsync(
        PanelServerConnection server, HestiaCpCommand command, IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var body = await SendAsync(server, command, arguments, returnCodeOnly: true, ct);
        var reading = HestiaCpReturnCodes.TryParse(body)
            ?? throw new HestiaCpProtocolException(
                $"The answer to {HestiaCpCommandNames.For(command)} is not a HestiaCP return code.");
        return Classify(command, reading.Code, reading.Number);
    }

    /// <summary>Runs a list command and reads its JSON.</summary>
    /// <typeparam name="T">The shape of the JSON.</typeparam>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="command">The command.</param>
    /// <param name="arguments">The arguments in order; the last one asks for JSON.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed answer, or the return code the command failed with.</returns>
    /// <exception cref="HestiaCpAccessRejectedException">The panel does not let the saved key in.</exception>
    /// <exception cref="HestiaCpProtocolException">
    /// The server answered an HTTP error, or a body that is neither the JSON nor a failing return
    /// code that is an outcome.
    /// </exception>
    /// <exception cref="HestiaCpServerSettingException">The saved host or port cannot name a panel.</exception>
    private async Task<HestiaCpReply<T>> QueryAsync<T>(
        PanelServerConnection server, HestiaCpCommand command, IReadOnlyList<string> arguments, CancellationToken ct)
        where T : class
    {
        var body = await SendAsync(server, command, arguments, returnCodeOnly: false, ct);
        var value = TryRead<T>(body);
        if (value is not null)
        {
            return HestiaCpReply<T>.Success(value);
        }

        // Not JSON: the command failed (HTTP 400 or 422 with a text body, or an older panel's HTTP 200 with text), and a
        // failed list command prints no code of its own. Ask the same read again for the code.
        var code = await RunAsync(server, command, arguments, ct);
        return code == HestiaCpReturnCode.Ok
            ? throw new HestiaCpProtocolException(
                $"The answer to {HestiaCpCommandNames.For(command)} is not the JSON that was asked for.")
            : HestiaCpReply<T>.Failure(code);
    }

    /// <summary>Lets a return code through when it is an outcome of the command, and raises it otherwise.</summary>
    /// <param name="command">The command that was sent.</param>
    /// <param name="code">The return code the panel answered.</param>
    /// <param name="number">The return code as the panel printed it: a number of at most ten digits.</param>
    /// <returns><paramref name="code"/>, when it is an outcome.</returns>
    /// <exception cref="HestiaCpAccessRejectedException">
    /// The API is disabled, or the panel refuses this address or key.
    /// </exception>
    /// <exception cref="HestiaCpProtocolException">
    /// The code says nothing about the account: the server is busy or broken, or the number is not documented.
    /// </exception>
    private static HestiaCpReturnCode Classify(HestiaCpCommand command, HestiaCpReturnCode code, int number)
    {
        if (HestiaCpReturnCodes.IsOutcome(code))
        {
            return code;
        }

        var commandName = HestiaCpCommandNames.For(command);
        var message = $"{commandName} was answered with return code {number}, which is not an outcome for an account.";
        throw HestiaCpReturnCodes.IsAccessRejected(code)
            ? new HestiaCpAccessRejectedException(message)
            : new HestiaCpProtocolException(message);
    }

    /// <summary>
    /// Raises the failure an HTTP error status stands for. The panel answers its own refusals of a request (a key that
    /// may not run the command, a disabled API) with an error status and, when the return code was asked for, that code
    /// as the body; a body that is not a number is not the panel's API at all.
    /// </summary>
    /// <param name="response">The error response.</param>
    /// <param name="command">The command that was sent.</param>
    /// <param name="returnCodeOnly">Whether the return code was asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that never completes normally.</returns>
    /// <exception cref="HestiaCpAccessRejectedException">The body says the API is disabled on the panel.</exception>
    /// <exception cref="HestiaCpProtocolException">Any other error status.</exception>
    private async Task ThrowForErrorStatusAsync(
        HttpResponseMessage response, HestiaCpCommand command, bool returnCodeOnly, CancellationToken ct)
    {
        var message = $"{HestiaCpCommandNames.For(command)} was answered with HTTP {(int)response.StatusCode}.";
        if (returnCodeOnly)
        {
            // The panel answers "the API is disabled" with its error status and the code 11 (or 21 for a key of an
            // ordinary user while the API is limited to administrators), unlike a command that ran and failed with 11,
            // which is answered HTTP 200.
            try
            {
                var body = await _http.ReadBoundedAsync(response, MaxErrorBodyBytes, CallTimeout, ct);
                var reading = HestiaCpReturnCodes.TryParse(Encoding.UTF8.GetString(body));
                if (reading is { Code: HestiaCpReturnCode.Disabled or HestiaCpReturnCode.ApiDisabled })
                {
                    throw new HestiaCpAccessRejectedException(message + " The API is disabled on the panel.");
                }
            }
            catch (PluginHttpException fault) when (fault.Fault == PluginHttpFault.TooLarge)
            {
                // A body longer than a return code is a web server's error page, not an answer of the panel's API.
            }
        }

        throw new HestiaCpProtocolException(message);
    }

    /// <summary>Reads a body as JSON of a given shape.</summary>
    /// <typeparam name="T">The shape of the JSON.</typeparam>
    /// <param name="body">The answer body.</param>
    /// <returns>The value, or <see langword="null"/> when the body is not JSON of that shape.</returns>
    private static T? TryRead<T>(string body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Sends one command.</summary>
    /// <param name="server">The server to send it to.</param>
    /// <param name="command">The command.</param>
    /// <param name="arguments">The arguments in order.</param>
    /// <param name="returnCodeOnly">Whether to ask for the return code instead of the command output.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body of the answer; it is read, never logged or put in an exception.</returns>
    /// <exception cref="HestiaCpAccessRejectedException">
    /// No usable key is saved (none, or one that is not <c>ACCESS_KEY_ID:SECRET_KEY</c>), in which case no request is
    /// made, or the server answered HTTP 401 or 403.
    /// </exception>
    /// <exception cref="HestiaCpProtocolException">
    /// The server answered another HTTP error, which is not an answer of the HestiaCP API (a failed list command that
    /// answers 400 or 422 is one), or the call did not complete (refused or dropped connection, a TLS error, the
    /// deadline, an answer over <see cref="MaxResponseBytes"/>, or an answer from another address). The outcome is then
    /// unknown.
    /// </exception>
    /// <exception cref="HestiaCpServerSettingException">The saved host or port cannot name a panel.</exception>
    private async Task<string> SendAsync(
        PanelServerConnection server,
        HestiaCpCommand command,
        IReadOnlyList<string> arguments,
        bool returnCodeOnly,
        CancellationToken ct)
    {
        if (!HestiaCpAccessKey.IsValid(server.AccessHash))
        {
            throw new HestiaCpAccessRejectedException(
                "The server has no usable access key saved: it must be ACCESS_KEY_ID:SECRET_KEY.");
        }

        var fields = new List<KeyValuePair<string, string>>
        {
            new(HashField, server.AccessHash),
            new(CommandField, HestiaCpCommandNames.For(command)),
        };
        if (returnCodeOnly)
        {
            fields.Add(new KeyValuePair<string, string>(ReturnCodeField, ReturnCodeYes));
        }

        for (var index = 0; index < arguments.Count; index++)
        {
            fields.Add(new KeyValuePair<string, string>(ArgumentFieldPrefix + (index + 1), arguments[index]));
        }

        // The fields go in the body, never the address: a password or a key in a query string would reach logs.
        using var request = new HttpRequestMessage(
            HttpMethod.Post, HestiaCpAddress.ApiUri(server))
        {
            Content = new FormUrlEncodedContent(fields),
        };
        try
        {
            using var client = _transport.CreateClient(server);
            using var response = await _http.SendAsync(client, request, CallTimeout, ct);
            PluginHttp.EnsureFinalHost(response, request.RequestUri!);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new HestiaCpAccessRejectedException(
                    $"{HestiaCpCommandNames.For(command)} was refused with HTTP {(int)response.StatusCode}.");
            }

            // A list command that fails answers its own error status with a text body (400, or 422 for an invalid
            // object) and no code, so the caller asks again for the code. With the return code switched on, a failed
            // command is answered HTTP 200 and the code, so any other error status there is not the panel's API.
            var failedList = !returnCodeOnly && response.StatusCode is HttpStatusCode.BadRequest
                or HttpStatusCode.UnprocessableEntity;
            if (!response.IsSuccessStatusCode && !failedList)
            {
                await ThrowForErrorStatusAsync(response, command, returnCodeOnly, ct);
            }

            var body = await _http.ReadBoundedAsync(response, MaxResponseBytes, CallTimeout, ct);
            return Encoding.UTF8.GetString(body);
        }
        catch (PluginHttpException fault)
        {
            // The one place a transport fault becomes the plugin's own error. The SDK message holds no address.
            throw new HestiaCpProtocolException(
                $"{HestiaCpCommandNames.For(command)} did not complete: {fault.Fault}.");
        }
    }
}
