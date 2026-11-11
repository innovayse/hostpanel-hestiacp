using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;

/// <summary>
/// Talks to the HestiaCP API: one form POST to <c>/api/</c> per command, authenticated by the access key in the
/// <c>hash</c> field. Every request is built on a client from the host's transport and is sent once; the transport never
/// repeats a request, and neither does this class.
/// </summary>
/// <remarks>
/// A command that returns nothing is sent with <c>returncode=yes</c>, so the answer is the return code alone. A list
/// command is sent without it, so the answer is the JSON; a body that is not JSON means the command failed, and the same
/// command is then asked again for its return code (a read, so repeating it is safe).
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

    /// <summary>The reading rules for HestiaCP's JSON: member names are exact, as the panel prints them.</summary>
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = false };

    /// <summary>The host's transport, the only source of HTTP clients.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Initializes the client.</summary>
    /// <param name="transport">The host's transport, the only source of HTTP clients.</param>
    public HestiaCpApiClient(IPanelTransport transport)
    {
        _transport = transport;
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
    public Task<HestiaCpReturnCode> AddWebDomainAsync(PanelServerConnection server, string userName, string domain, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.AddDomain, [userName, domain], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> SuspendUserAsync(PanelServerConnection server, string userName, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.SuspendUser, [userName], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> UnsuspendUserAsync(PanelServerConnection server, string userName, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.UnsuspendUser, [userName], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> DeleteUserAsync(PanelServerConnection server, string userName, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.DeleteUser, [userName], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> ChangePackageAsync(PanelServerConnection server, string userName, string package, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.ChangeUserPackage, [userName, package], ct);
    }

    /// <inheritdoc/>
    public Task<HestiaCpReturnCode> ChangePasswordAsync(PanelServerConnection server, string userName, string password, CancellationToken ct)
    {
        return RunAsync(server, HestiaCpCommand.ChangeUserPassword, [userName, password], ct);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<HestiaCpUser>> GetUserAsync(PanelServerConnection server, string userName, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpUserWire>>(server, HestiaCpCommand.ListUser, [userName, HestiaCpCommandNames.JsonFormat], ct);
        if (reply.Code != HestiaCpReturnCode.Ok)
        {
            return new HestiaCpReply<HestiaCpUser>(reply.Code, null);
        }

        // The object is keyed by the user name, and a single user was asked for.
        var entry = reply.Value!.FirstOrDefault();
        return entry.Value is null
            ? throw new HestiaCpProtocolException("The user listing held no user.")
            : new HestiaCpReply<HestiaCpUser>(HestiaCpReturnCode.Ok, HestiaCpUserMapper.ToUser(entry.Key, entry.Value));
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<HestiaCpUser>>> ListUsersAsync(PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpUserWire>>(server, HestiaCpCommand.ListUsers, [HestiaCpCommandNames.JsonFormat], ct);
        if (reply.Code != HestiaCpReturnCode.Ok)
        {
            return new HestiaCpReply<IReadOnlyList<HestiaCpUser>>(reply.Code, null);
        }

        IReadOnlyList<HestiaCpUser> users = reply.Value!.Select(entry => HestiaCpUserMapper.ToUser(entry.Key, entry.Value)).ToList();
        return new HestiaCpReply<IReadOnlyList<HestiaCpUser>>(HestiaCpReturnCode.Ok, users);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<string>>> ListWebDomainsAsync(PanelServerConnection server, string userName, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, JsonElement>>(server, HestiaCpCommand.ListWebDomains, [userName, HestiaCpCommandNames.JsonFormat], ct);
        return KeysOf(reply);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<IReadOnlyList<string>>> ListPackagesAsync(PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, JsonElement>>(server, HestiaCpCommand.ListUserPackages, [HestiaCpCommandNames.JsonFormat], ct);
        return KeysOf(reply);
    }

    /// <inheritdoc/>
    public async Task<HestiaCpReply<string>> GetVersionAsync(PanelServerConnection server, CancellationToken ct)
    {
        var reply = await QueryAsync<Dictionary<string, HestiaCpSysConfigWire>>(server, HestiaCpCommand.ListSysConfig, [HestiaCpCommandNames.JsonFormat], ct);
        if (reply.Code != HestiaCpReturnCode.Ok)
        {
            return new HestiaCpReply<string>(reply.Code, null);
        }

        var version = reply.Value!.Values.Select(config => config.Version).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        return new HestiaCpReply<string>(HestiaCpReturnCode.Ok, version);
    }

    /// <summary>Keeps the names of an object whose members are the things listed, as <c>v-list-web-domains</c> prints domains.</summary>
    /// <param name="reply">The parsed answer.</param>
    /// <returns>The member names in the order the panel printed them, or the failing return code.</returns>
    private static HestiaCpReply<IReadOnlyList<string>> KeysOf(HestiaCpReply<Dictionary<string, JsonElement>> reply)
    {
        IReadOnlyList<string>? names = reply.Value?.Keys.ToList();
        return new HestiaCpReply<IReadOnlyList<string>>(reply.Code, names);
    }

    /// <summary>Runs a command that returns nothing but its return code.</summary>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="command">The command.</param>
    /// <param name="arguments">The arguments in order, secrets included.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The return code.</returns>
    /// <exception cref="HestiaCpProtocolException">The server answered an HTTP error, or something that is not a number.</exception>
    private async Task<HestiaCpReturnCode> RunAsync(PanelServerConnection server, HestiaCpCommand command, IReadOnlyList<string> arguments, CancellationToken ct)
    {
        if (!arguments.All(HestiaCpArgument.IsSendable))
        {
            return HestiaCpReturnCode.InvalidArguments;
        }

        var answer = await SendAsync(server, command, arguments, returnCodeOnly: true, ct);
        if (answer.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return HestiaCpReturnCode.AccessKeyRejected;
        }

        EnsureSuccess(command, answer.Status);
        var code = HestiaCpReturnCodes.TryParse(answer.Body)
            ?? throw new HestiaCpProtocolException($"The answer to {HestiaCpCommandNames.For(command)} is not a HestiaCP return code.");

        // A failure this plugin cannot name is not a refusal to report: it is thrown, so the host retries the call.
        return code == HestiaCpReturnCode.Unrecognized
            ? throw new HestiaCpProtocolException($"The answer to {HestiaCpCommandNames.For(command)} is a return code HestiaCP does not document.")
            : code;
    }

    /// <summary>Runs a list command and reads its JSON.</summary>
    /// <typeparam name="T">The shape of the JSON.</typeparam>
    /// <param name="server">The server to run the command on.</param>
    /// <param name="command">The command.</param>
    /// <param name="arguments">The arguments in order; the last one asks for JSON.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed answer, or the return code the command failed with.</returns>
    /// <exception cref="HestiaCpProtocolException">The server answered an HTTP error, or a body that is neither the JSON nor a failing return code.</exception>
    private async Task<HestiaCpReply<T>> QueryAsync<T>(PanelServerConnection server, HestiaCpCommand command, IReadOnlyList<string> arguments, CancellationToken ct)
        where T : class
    {
        if (!arguments.All(HestiaCpArgument.IsSendable))
        {
            return new HestiaCpReply<T>(HestiaCpReturnCode.InvalidArguments, null);
        }

        var answer = await SendAsync(server, command, arguments, returnCodeOnly: false, ct);
        if (answer.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new HestiaCpReply<T>(HestiaCpReturnCode.AccessKeyRejected, null);
        }

        EnsureSuccess(command, answer.Status);
        var value = TryRead<T>(answer.Body);
        if (value is not null)
        {
            return new HestiaCpReply<T>(HestiaCpReturnCode.Ok, value);
        }

        // Not JSON: the command failed, and a failed list command prints no code of its own. Ask the same read again for the code.
        var code = await RunAsync(server, command, arguments, ct);
        return code == HestiaCpReturnCode.Ok
            ? throw new HestiaCpProtocolException($"The answer to {HestiaCpCommandNames.For(command)} is not the JSON that was asked for.")
            : new HestiaCpReply<T>(code, null);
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
            return JsonSerializer.Deserialize<T>(body, SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Refuses an HTTP error status, which is not an answer of HestiaCP's API.</summary>
    /// <param name="command">The command that was sent.</param>
    /// <param name="status">The HTTP status.</param>
    /// <exception cref="HestiaCpProtocolException">The status is not a success.</exception>
    private static void EnsureSuccess(HestiaCpCommand command, HttpStatusCode status)
    {
        if ((int)status is < 200 or > 299)
        {
            throw new HestiaCpProtocolException($"{HestiaCpCommandNames.For(command)} was answered with HTTP {(int)status}.");
        }
    }

    /// <summary>Sends one command.</summary>
    /// <param name="server">The server to send it to.</param>
    /// <param name="command">The command.</param>
    /// <param name="arguments">The arguments in order.</param>
    /// <param name="returnCodeOnly">Whether to ask for the return code instead of the command's output.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The HTTP status and body; a server with no saved key is answered as a rejected key without a request being made.</returns>
    private async Task<HestiaCpAnswer> SendAsync(
        PanelServerConnection server,
        HestiaCpCommand command,
        IReadOnlyList<string> arguments,
        bool returnCodeOnly,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(server.AccessHash) || !HestiaCpArgument.IsSendable(server.AccessHash))
        {
            return new HestiaCpAnswer(HttpStatusCode.Unauthorized, string.Empty);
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
        using var request = new HttpRequestMessage(HttpMethod.Post, HestiaCpAddress.ApiUri(server.Hostname, server.Port, server.UseSsl))
        {
            Content = new FormUrlEncodedContent(fields),
        };
        using var client = _transport.CreateClient();
        using var response = await client.SendAsync(request, ct);
        return new HestiaCpAnswer(response.StatusCode, await response.Content.ReadAsStringAsync(ct));
    }
}
