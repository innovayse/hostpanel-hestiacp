using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Infrastructure;

/// <summary>
/// The commands behind the product options (addresses, shells, certificates) as they go on the wire, and the way an
/// error status that says the API is disabled is read.
/// </summary>
public sealed class HestiaCpApiClientOptionsTests
{
    /// <summary>The fake panel the client talks to.</summary>
    private readonly FakeHestiaPanel _panel = new();

    /// <summary>The client under test.</summary>
    private readonly HestiaCpApiClient _client;

    /// <summary>A server connection with the fake's access key.</summary>
    private readonly PanelServerConnection _server = PluginHarness.Connection(FakeHestiaPanel.AccessKey);

    /// <summary>Initializes the test with a client over the fake panel.</summary>
    public HestiaCpApiClientOptionsTests()
    {
        _client = new HestiaCpApiClient(new FakePanelTransport(_panel), TimeProvider.System);
    }

    /// <summary>The address is the third argument of <c>v-add-domain</c>, after the user and the domain.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task AddWebDomainAsync_WithAnAddress_SendsItAsTheThirdArgument()
    {
        _panel.AddUser("acme");

        var code = await _client.AddWebDomainAsync(_server, "acme", "acme.example.test", "192.0.2.10", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, code);
        Assert.Equal(new[] { "acme", "acme.example.test", "192.0.2.10" }, Assert.Single(_panel.Commands).Arguments);
    }

    /// <summary>Without an address only the user and the domain are sent, so the panel picks the user's default.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task AddWebDomainAsync_WithoutAnAddress_SendsTwoArguments()
    {
        _panel.AddUser("acme");

        await _client.AddWebDomainAsync(_server, "acme", "acme.example.test", null, CancellationToken.None);

        Assert.Equal(new[] { "acme", "acme.example.test" }, Assert.Single(_panel.Commands).Arguments);
    }

    /// <summary>The address list is read as JSON, with its owner, its kind and its translated address.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListSystemIpsAsync_ReadsEveryAddress()
    {
        _panel.AddIp("10.0.0.5", "acme", dedicated: true, nat: "198.51.100.5");

        var reply = await _client.ListSystemIpsAsync(_server, CancellationToken.None);

        Assert.True(reply.TryGet(out var addresses));
        Assert.Equal(new[] { "10.0.0.5", "192.0.2.10" }, addresses.Select(ip => ip.Address).Order().ToArray());
        var dedicated = addresses.Single(ip => ip.Address == "10.0.0.5");
        Assert.True(dedicated.IsDedicated);
        Assert.Equal("acme", dedicated.Owner);
        Assert.Equal("198.51.100.5", dedicated.NatAddress);
        var shared = addresses.Single(ip => ip.Address == "192.0.2.10");
        Assert.False(shared.IsDedicated);
        Assert.Null(shared.NatAddress);
        Assert.False(Assert.Single(_panel.Commands).ReturnCodeOnly);
    }

    /// <summary>The shell list is a JSON array of base names.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListShellsAsync_ReadsTheNames()
    {
        var reply = await _client.ListShellsAsync(_server, CancellationToken.None);

        Assert.True(reply.TryGet(out var shells));
        Assert.Equal(new[] { "bash", "nologin", "sh" }, shells.ToArray());
        Assert.Equal("v-list-sys-shells", Assert.Single(_panel.Commands).Command);
    }

    /// <summary>The shell is changed with the user first and the shell second.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangeUserShellAsync_SendsUserThenShell()
    {
        _panel.AddUser("acme");

        var code = await _client.ChangeUserShellAsync(_server, "acme", "bash", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, code);
        var sent = Assert.Single(_panel.Commands);
        Assert.Equal("v-change-user-shell", sent.Command);
        Assert.Equal(new[] { "acme", "bash" }, sent.Arguments);
    }

    /// <summary>The certificate is queued with the user first and the domain second, and no aliases.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ScheduleLetsEncryptAsync_SendsUserThenDomain()
    {
        _panel.AddUser("acme", domain: "acme.example.test");

        var code = await _client.ScheduleLetsEncryptAsync(_server, "acme", "acme.example.test", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, code);
        var sent = Assert.Single(_panel.Commands);
        Assert.Equal("v-schedule-letsencrypt-domain", sent.Command);
        Assert.Equal(new[] { "acme", "acme.example.test" }, sent.Arguments);
    }

    /// <summary>
    /// The panel answers a disabled API with an error status and the code in the body, unlike a command that ran and
    /// failed with the same code, which is answered HTTP 200. The first is a rejected server setting.
    /// </summary>
    /// <param name="code">The code in the body.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData("11")]
    [InlineData("21")]
    public async Task Command_ApiDisabledWithAnErrorStatus_ThrowsAccessRejected(string code)
    {
        _panel.ForcedStatus = HttpStatusCode.BadRequest;
        _panel.ForcedStatusBody = code;

        var failure = await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));

        Assert.Contains("400", failure.Message);
    }

    /// <summary>A command that ran and answered code 11 with HTTP 200 is not the API being disabled: it is raised as a failure.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Command_SubsystemDisabledWithStatus200_ThrowsProtocolException()
    {
        _panel.ForcedBody = "11";

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.ScheduleLetsEncryptAsync(_server, "acme", "acme.example.test", CancellationToken.None));
    }

    /// <summary>An error page that is far longer than a return code is a web server's, not the panel's.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Command_LongErrorPage_ThrowsProtocolExceptionWithTheStatus()
    {
        _panel.ForcedStatus = HttpStatusCode.BadGateway;
        _panel.ForcedStatusBody = new string('x', 1000);

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));

        Assert.Contains("502", failure.Message);
        Assert.DoesNotContain("xxxx", failure.Message);
    }

    /// <summary>An error status with a code that is not about the API being disabled stays a protocol failure.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Command_ErrorStatusWithAnotherCode_ThrowsProtocolException()
    {
        _panel.ForcedStatus = HttpStatusCode.BadRequest;
        _panel.ForcedStatusBody = "14";

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
    }
}
