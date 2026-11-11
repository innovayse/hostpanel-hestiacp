using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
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
        var acme = Assert.Single(reply.Value!, candidate => candidate.Name == "acme");
        Assert.Equal("premium", acme.Package);
        Assert.True(acme.IsSuspended);
        Assert.False(acme.IsAdministrator);
        Assert.Equal(2L * 1048576, acme.DiskUsedBytes);
        Assert.Equal(1024L * 1048576, acme.DiskLimitBytes);
        Assert.Equal(3L * 1048576, acme.BandwidthUsedBytes);
        Assert.Null(acme.BandwidthLimitBytes);
        Assert.Contains(reply.Value!, candidate => candidate.Name == FakeHestiaPanel.AdministratorName && candidate.IsAdministrator);
    }

    /// <summary>A user the panel does not hold is a NotExist code, read by asking the same command for its code.</summary>
    [Fact]
    public async Task GetUserAsync_UnknownUser_AnswersNotExistAfterAskingForTheCode()
    {
        var reply = await _client.GetUserAsync(_server, "ghost", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.NotExist, reply.Code);
        Assert.Null(reply.Value);
        Assert.Equal(new[] { false, true }, _panel.Commands.Select(command => command.ReturnCodeOnly).ToArray());
    }

    /// <summary>The web domains and the packages are the member names of the JSON object the panel prints.</summary>
    [Fact]
    public async Task ListWebDomainsAndPackagesAsync_ReadTheMemberNames()
    {
        _panel.AddUser("acme", "default", "acme.example.test");

        var domains = await _client.ListWebDomainsAsync(_server, "acme", CancellationToken.None);
        var packages = await _client.ListPackagesAsync(_server, CancellationToken.None);

        Assert.Equal(new[] { "acme.example.test" }, domains.Value);
        Assert.Equal(new[] { "default", "premium" }, packages.Value!.OrderBy(name => name, StringComparer.Ordinal).ToArray());
    }

    /// <summary>The version is read from the panel configuration.</summary>
    [Fact]
    public async Task GetVersionAsync_ReadsTheVersionFromTheConfiguration()
    {
        var reply = await _client.GetVersionAsync(_server, CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, reply.Code);
        Assert.Equal("1.8.12", reply.Value);
    }

    /// <summary>A server with no saved key is answered as a rejected key and nothing is sent.</summary>
    [Fact]
    public async Task SuspendUserAsync_NoSavedKey_IsRejectedWithoutARequest()
    {
        var code = await _client.SuspendUserAsync(PluginHarness.Connection(null), "acme", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.AccessKeyRejected, code);
        Assert.Empty(_panel.Commands);
    }

    /// <summary>An HTTP 401 from the panel is a rejected key, for an action and for a list alike.</summary>
    [Fact]
    public async Task Commands_WrongKey_AreRejected()
    {
        var wrong = PluginHarness.Connection("OTHER:key");

        Assert.Equal(HestiaCpReturnCode.AccessKeyRejected, await _client.SuspendUserAsync(wrong, "acme", CancellationToken.None));
        Assert.Equal(HestiaCpReturnCode.AccessKeyRejected, (await _client.ListUsersAsync(wrong, CancellationToken.None)).Code);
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
