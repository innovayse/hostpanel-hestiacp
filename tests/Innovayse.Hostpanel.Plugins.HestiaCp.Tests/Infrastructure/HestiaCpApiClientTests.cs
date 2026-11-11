using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Infrastructure;

/// <summary>The API client: what it puts on the wire, how it reads each kind of answer, and what a failure reveals.</summary>
public class HestiaCpApiClientTests
{
    /// <summary>The fake panel the client talks to.</summary>
    private readonly FakeHestiaPanel _panel = new();

    /// <summary>The client under test.</summary>
    private readonly HestiaCpApiClient _client;

    /// <summary>A server connection with the fake's access key.</summary>
    private readonly PanelServerConnection _server = PluginHarness.Connection(FakeHestiaPanel.AccessKey);

    /// <summary>Initializes the test with a client over the fake panel.</summary>
    public HestiaCpApiClientTests()
    {
        _client = new HestiaCpApiClient(new FakePanelTransport(_panel));
    }

    /// <summary>A command is one POST to the API address, with the key, the command and the arguments in the body only.</summary>
    [Fact]
    public async Task AddUserAsync_SendsKeyCommandAndArgumentsInTheBodyOnly()
    {
        var code = await _client.AddUserAsync(_server, "acme", "Secret-Pass-1", "owner@client.example.test", "default", "Acme Owner", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, code);
        var sent = Assert.Single(_panel.Commands);
        Assert.Equal("https://panel.example.test:8083/api/", sent.Uri.AbsoluteUri);
        Assert.Equal(string.Empty, sent.Uri.Query);
        Assert.Equal("v-add-user", sent.Command);
        Assert.Equal(new[] { "acme", "Secret-Pass-1", "owner@client.example.test", "default", "Acme Owner" }, sent.Arguments);
        Assert.Equal(FakeHestiaPanel.AccessKey, sent.Hash);
        Assert.True(sent.ReturnCodeOnly);
    }

    /// <summary>A client with no name sends no name argument at all.</summary>
    [Fact]
    public async Task AddUserAsync_NoDisplayName_SendsFourArguments()
    {
        await _client.AddUserAsync(_server, "acme", "Secret-Pass-1", "owner@client.example.test", "default", null, CancellationToken.None);

        Assert.Equal(4, Assert.Single(_panel.Commands).Arguments.Count);
    }

    /// <summary>A list command is not sent with the return code switch, so the panel answers the JSON.</summary>
    [Fact]
    public async Task ListUsersAsync_AsksForJsonNotForTheReturnCode()
    {
        await _client.ListUsersAsync(_server, CancellationToken.None);

        var sent = Assert.Single(_panel.Commands);
        Assert.Equal("v-list-users", sent.Command);
        Assert.False(sent.ReturnCodeOnly);
        Assert.Equal(new[] { "json" }, sent.Arguments);
    }

    /// <summary>Users are read with their package, state, role and sizes converted from megabytes to bytes.</summary>
    [Fact]
    public async Task ListUsersAsync_ReadsEveryUserWithItsFigures()
    {
        var user = _panel.AddUser("acme", "premium");
        user.Suspended = true;
        user.DiskUsed = "2";
        user.DiskQuota = "1024";
        user.BandwidthUsed = "3";

        var reply = await _client.ListUsersAsync(_server, CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, reply.Code);
        var users = Got(reply);
        var acme = Assert.Single(users, candidate => candidate.Name == "acme");
        Assert.Equal("premium", acme.Package);
        Assert.True(acme.IsSuspended);
        Assert.False(acme.IsAdministrator);
        Assert.Equal(2L * HestiaCpQuantity.BytesPerMegabyte, acme.DiskUsedBytes);
        Assert.Equal(1024L * HestiaCpQuantity.BytesPerMegabyte, acme.DiskLimitBytes);
        Assert.Equal(3L * HestiaCpQuantity.BytesPerMegabyte, acme.BandwidthUsedBytes);
        Assert.Null(acme.BandwidthLimitBytes);
        Assert.Contains(users, candidate => candidate.Name == FakeHestiaPanel.AdministratorName && candidate.IsAdministrator);
    }

    /// <summary>A user the panel does not hold is a NotExist code, read by asking the same command for its code.</summary>
    [Fact]
    public async Task GetUserAsync_UnknownUser_AnswersNotExistAfterAskingForTheCode()
    {
        var reply = await _client.GetUserAsync(_server, "ghost", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.NotExist, reply.Code);
        Assert.False(reply.TryGet(out _));
        Assert.Equal(new[] { false, true }, _panel.Commands.Select(command => command.ReturnCodeOnly).ToArray());
    }

    /// <summary>The web domains and the packages are the member names of the JSON object the panel prints.</summary>
    [Fact]
    public async Task ListWebDomainsAndPackagesAsync_ReadTheMemberNames()
    {
        _panel.AddUser("acme", "default", "acme.example.test");

        var domains = await _client.ListWebDomainsAsync(_server, "acme", CancellationToken.None);
        var packages = await _client.ListPackagesAsync(_server, CancellationToken.None);

        Assert.Equal(new[] { "acme.example.test" }, Got(domains));
        Assert.Equal(new[] { "default", "premium" }, Got(packages).OrderBy(name => name, StringComparer.Ordinal).ToArray());
    }

    /// <summary>The version is read from the panel configuration.</summary>
    [Fact]
    public async Task GetVersionAsync_ReadsTheVersionFromTheConfiguration()
    {
        var reply = await _client.GetVersionAsync(_server, CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, reply.Code);
        Assert.Equal("1.8.12", Got(reply));
    }

    /// <summary>A server with no saved key, or one that cannot be sent, is raised as a rejected key and nothing is sent.</summary>
    /// <param name="key">The saved key.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("KEY\r\nX:secret")]
    public async Task SuspendUserAsync_NoUsableKey_ThrowsAccessRejectedWithoutARequest(string? key)
    {
        var failure = await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(() => _client.SuspendUserAsync(PluginHarness.Connection(key), "acme", CancellationToken.None));

        Assert.DoesNotContain("secret", failure.Message);
        Assert.Empty(_panel.Commands);
    }

    /// <summary>An HTTP 401 from the panel is a rejected key, for an action and for a list alike.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Commands_WrongKey_ThrowAccessRejected()
    {
        var wrong = PluginHarness.Connection("OTHER:key");

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(() => _client.SuspendUserAsync(wrong, "acme", CancellationToken.None));
        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(() => _client.ListUsersAsync(wrong, CancellationToken.None));
    }

    /// <summary>The codes that say nothing about the account are raised, with no part of the answer in the message.</summary>
    /// <param name="number">The return code the panel prints.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData("7")]
    [InlineData("11")]
    [InlineData("12")]
    [InlineData("14")]
    [InlineData("15")]
    [InlineData("16")]
    [InlineData("17")]
    [InlineData("18")]
    [InlineData("19")]
    [InlineData("20")]
    [InlineData("99")]
    public async Task Command_CodeThatIsNotAnOutcome_ThrowsProtocolException(string number)
    {
        _panel.ForcedBody = number;

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(() => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));

        Assert.Contains("return code", failure.Message);
    }

    /// <summary>A disabled API and a refused call are raised as a rejected key, which the connection test reports as a failed authentication.</summary>
    /// <param name="number">The return code the panel prints.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData("21")]
    [InlineData("22")]
    public async Task Command_ApiDisabledOrRefused_ThrowsAccessRejected(string number)
    {
        _panel.ForcedBody = number;

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(() => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>A user that is null in the listing is a protocol failure, not a null reference.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListUsersAsync_NullUserEntry_ThrowsProtocolException()
    {
        _panel.ForcedBody = "{\"acme\": null}";

        await Assert.ThrowsAsync<HestiaCpProtocolException>(() => _client.ListUsersAsync(_server, CancellationToken.None));
        await Assert.ThrowsAsync<HestiaCpProtocolException>(() => _client.GetUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>The 5xx answers are raised, whatever the status.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Command_ServerError_ThrowsProtocolException(HttpStatusCode status)
    {
        _panel.ForcedStatus = status;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(() => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>Reads the data of a reply that must be a success.</summary>
    /// <typeparam name="T">The kind of data.</typeparam>
    /// <param name="reply">The reply.</param>
    /// <returns>The data.</returns>
    private static T Got<T>(HestiaCpReply<T> reply)
        where T : class
    {
        return reply.TryGet(out var value) ? value : throw new InvalidOperationException("The reply is a failure.");
    }

    /// <summary>An HTTP error that is not an authentication failure is raised, and its message names neither the body nor a secret.</summary>
    [Fact]
    public async Task AddUserAsync_ServerError_ThrowsWithoutRevealingAnything()
    {
        _panel.ForcedStatus = HttpStatusCode.InternalServerError;

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.AddUserAsync(_server, "acme", "Secret-Pass-1", "owner@client.example.test", "default", null, CancellationToken.None));

        Assert.Contains("500", failure.Message);
        Assert.DoesNotContain("Secret-Pass-1", failure.Message);
        Assert.DoesNotContain(FakeHestiaPanel.AccessKey, failure.Message);
        Assert.DoesNotContain("unavailable", failure.Message);
    }

    /// <summary>A refused connection reaches the caller as it is: the outcome is unknown.</summary>
    [Fact]
    public async Task SuspendUserAsync_ConnectionRefused_Propagates()
    {
        _panel.Failure = new HttpRequestException("connection refused");

        await Assert.ThrowsAsync<HttpRequestException>(() => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>A cancelled call throws as cancellation.</summary>
    [Fact]
    public async Task SuspendUserAsync_Cancelled_ThrowsOperationCanceled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _client.SuspendUserAsync(_server, "acme", cancelled.Token));
    }
}
