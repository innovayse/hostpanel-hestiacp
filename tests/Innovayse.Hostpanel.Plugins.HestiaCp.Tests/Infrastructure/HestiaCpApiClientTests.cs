using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Infrastructure;

/// <summary>
/// The API client: what it puts on the wire, how it reads each kind of answer, and what a failure reveals.
/// </summary>
public sealed class HestiaCpApiClientTests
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
        _client = new HestiaCpApiClient(new FakePanelTransport(_panel), TimeProvider.System);
    }

    /// <summary>
    /// A command is one POST to the API address, with the key, the command and the arguments in the body only.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task AddUserAsync_SendsKeyCommandAndArgumentsInTheBodyOnly()
    {
        var code = await _client.AddUserAsync(
            _server,
            "acme",
            "Secret-Pass-1",
            "owner@client.example.test",
            "default",
            "Acme Owner",
            CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, code);
        var sent = Assert.Single(_panel.Commands);
        Assert.Equal("https://panel.example.test:8083/api/", sent.Uri.AbsoluteUri);
        Assert.Equal(string.Empty, sent.Uri.Query);
        Assert.Equal("v-add-user", sent.Command);
        Assert.Equal(
            new[] { "acme", "Secret-Pass-1", "owner@client.example.test", "default", "Acme Owner" }, sent.Arguments);
        Assert.Equal(FakeHestiaPanel.AccessKey, sent.Hash);
        Assert.True(sent.ReturnCodeOnly);
    }

    /// <summary>A client with no name sends no name argument at all.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task AddUserAsync_NoDisplayName_SendsFourArguments()
    {
        await _client.AddUserAsync(
            _server, "acme", "Secret-Pass-1", "owner@client.example.test", "default", null, CancellationToken.None);

        Assert.Equal(4, Assert.Single(_panel.Commands).Arguments.Count);
    }

    /// <summary>A list command is not sent with the return code switch, so the panel answers the JSON.</summary>
    /// <returns>A task that completes when the check is done.</returns>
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
    /// <returns>A task that completes when the check is done.</returns>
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
        Assert.Contains(
            users, candidate => candidate.Name == FakeHestiaPanel.AdministratorName && candidate.IsAdministrator);
    }

    /// <summary>
    /// A user the panel does not hold is a NotExist code, read by asking the same command for its code.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetUserAsync_UnknownUser_AnswersNotExistAfterAskingForTheCode()
    {
        var reply = await _client.GetUserAsync(_server, "ghost", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.NotExist, reply.Code);
        Assert.False(reply.TryGet(out _));
        Assert.Equal(new[] { false, true }, _panel.Commands.Select(command => command.ReturnCodeOnly).ToArray());
    }

    /// <summary>The web domains are the member names of the JSON object the panel prints.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListWebDomainsAsync_ReadsTheMemberNames()
    {
        _panel.AddUser("acme", "default", "acme.example.test");

        var domains = await _client.ListWebDomainsAsync(_server, "acme", CancellationToken.None);

        Assert.Equal(new[] { "acme.example.test" }, Got(domains));
    }

    /// <summary>
    /// A package is read with its name from the member name and its limits converted: megabytes to bytes, counts as
    /// numbers, and <c>unlimited</c> as no limit.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListPackagesAsync_ReadsEveryPackageWithItsLimits()
    {
        _panel.SetPackageLimits(
            "premium",
            new Dictionary<string, string>
            {
                ["DISK_QUOTA"] = "2048",
                ["BANDWIDTH"] = "10240",
                ["WEB_DOMAINS"] = "5",
                ["MAIL_ACCOUNTS"] = "20",
                ["DATABASES"] = "3",
            });

        var packages = Got(await _client.ListPackagesAsync(_server, CancellationToken.None));

        Assert.Equal(
            new[] { "default", "premium" }, packages.Select(package => package.Name).Order(StringComparer.Ordinal));
        var premium = Assert.Single(packages, package => package.Name == "premium");
        Assert.Equal(2048L * HestiaCpQuantity.BytesPerMegabyte, premium.DiskLimitBytes);
        Assert.Equal(10240L * HestiaCpQuantity.BytesPerMegabyte, premium.BandwidthLimitBytes);
        Assert.Equal(5, premium.DomainsLimit);
        Assert.Equal(20, premium.MailboxesLimit);
        Assert.Equal(3, premium.DatabasesLimit);
        var unlimited = Assert.Single(packages, package => package.Name == "default");
        Assert.Null(unlimited.DiskLimitBytes);
        Assert.Null(unlimited.BandwidthLimitBytes);
        Assert.Null(unlimited.DomainsLimit);
        Assert.Null(unlimited.MailboxesLimit);
        Assert.Null(unlimited.DatabasesLimit);
    }

    /// <summary>A user is read with the counts and the limits of its domains, mail accounts and databases.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetUserAsync_ReadsTheCountsAndTheirLimits()
    {
        var user = _panel.AddUser("acme");
        user.WebDomainsUsed = "2";
        user.WebDomainsQuota = "10";
        user.MailAccountsUsed = "4";
        user.DatabasesUsed = "1";
        user.DatabasesQuota = "5";

        var acme = Got(await _client.GetUserAsync(_server, "acme", CancellationToken.None));

        Assert.Equal(2, acme.DomainsUsed);
        Assert.Equal(10, acme.DomainsLimit);
        Assert.Equal(4, acme.MailboxesUsed);
        Assert.Null(acme.MailboxesLimit);
        Assert.Equal(1, acme.DatabasesUsed);
        Assert.Equal(5, acme.DatabasesLimit);
    }

    /// <summary>The version is read from the panel configuration.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetVersionAsync_ReadsTheVersionFromTheConfiguration()
    {
        var reply = await _client.GetVersionAsync(_server, CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.Ok, reply.Code);
        Assert.Equal("1.8.12", Got(reply));
    }

    /// <summary>
    /// A server with no saved key, one that cannot be sent, or one that is not <c>ACCESS_KEY_ID:SECRET_KEY</c> with the
    /// lengths the panel reads, is raised as a rejected key and nothing is sent.
    /// </summary>
    /// <param name="key">The saved key.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("KEY\r\nX:secret")]
    [InlineData("KEYID1234:synthetic-secret-value")]
    [InlineData("NOCOLONHERE")]
    public async Task SuspendUserAsync_NoUsableKey_ThrowsAccessRejectedWithoutARequest(string? key)
    {
        var failure = await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _client.SuspendUserAsync(PluginHarness.Connection(key), "acme", CancellationToken.None));

        Assert.DoesNotContain("secret", failure.Message);
        Assert.Empty(_panel.Commands);
    }

    /// <summary>An HTTP 401 from the panel is a rejected key, for an action and for a list alike.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Commands_WrongKey_ThrowAccessRejected()
    {
        var wrong = PluginHarness.Connection(FakeHestiaPanel.WrongAccessKey);

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _client.SuspendUserAsync(wrong, "acme", CancellationToken.None));
        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _client.ListUsersAsync(wrong, CancellationToken.None));
    }

    /// <summary>
    /// The codes that say nothing about the account are raised, with no part of the answer in the message.
    /// </summary>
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
    [InlineData("22")]
    [InlineData("99")]
    public async Task Command_CodeThatIsNotAnOutcome_ThrowsProtocolException(string number)
    {
        _panel.ForcedBody = number;

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));

        Assert.Contains("return code " + number, failure.Message);
    }

    /// <summary>
    /// A disabled API, return code 21, is raised as a rejected key, which the connection test reports as
    /// a failed authentication.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Command_ApiDisabled_ThrowsAccessRejected()
    {
        _panel.ForcedBody = "21";

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>An HTTP 403 from the panel is a rejected key, as the 401 is.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Command_Forbidden403_ThrowsAccessRejected()
    {
        _panel.ForcedStatus = HttpStatusCode.Forbidden;

        var failure = await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));

        Assert.Contains("403", failure.Message);
    }

    /// <summary>
    /// A failed list command answers HTTP 200 with text, which is how the client learns the return code; a 404 is a
    /// foreign server, not a failed command.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetUserAsync_NotFound404_ThrowsProtocolException()
    {
        _panel.ForcedStatus = HttpStatusCode.NotFound;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.GetUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>An answer larger than the cap is not read, and the failure is raised.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListUsersAsync_AnswerOverTheCap_Throws()
    {
        _panel.ForcedBody = new string('x', HestiaCpApiClient.MaxResponseBytes + 1);

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.ListUsersAsync(_server, CancellationToken.None));
    }

    /// <summary>A streamed answer with no length is cut off at the cap too, not read to its end.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListUsersAsync_StreamedAnswerOverTheCap_Throws()
    {
        _panel.StreamedBodyBytes = HestiaCpApiClient.MaxResponseBytes + 1;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.ListUsersAsync(_server, CancellationToken.None));
    }

    /// <summary>A panel that prints an empty version is a version of nothing, not a failure.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task GetVersionAsync_EmptyVersion_IsAnEmptyString()
    {
        _panel.Version = string.Empty;

        var reply = await _client.GetVersionAsync(_server, CancellationToken.None);

        Assert.Equal(string.Empty, Got(reply));
    }

    /// <summary>
    /// A role is read without regard to case, so an administrator printed as <c>ADMIN</c> is not a hosting account.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListUsersAsync_RoleInAnyCase_IsAdministrator()
    {
        _panel.AddUser("boss").Role = "ADMIN";

        var users = Got(await _client.ListUsersAsync(_server, CancellationToken.None));

        Assert.True(Assert.Single(users, user => user.Name == "boss").IsAdministrator);
    }

    /// <summary>A client cannot be built without the host's transport or a clock.</summary>
    [Fact]
    public void Constructor_NullDependency_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new HestiaCpApiClient(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>(
            () => new HestiaCpApiClient(new FakePanelTransport(_panel), null!));
    }

    /// <summary>A user that is null in the listing is a protocol failure, not a null reference.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListUsersAsync_NullUserEntry_ThrowsProtocolException()
    {
        _panel.ForcedBody = "{\"acme\": null}";

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.ListUsersAsync(_server, CancellationToken.None));
        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.GetUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>
    /// A list command that fails answers HTTP 400, or 422 for an invalid object, with a text body: the code is asked for
    /// again and answered, not raised as a foreign server.
    /// </summary>
    /// <param name="status">The HTTP status the failed list command is answered with.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task GetUserAsync_FailedListWithErrorStatus_AnswersTheCodeFromTheSecondAsk(HttpStatusCode status)
    {
        _panel.ForcedFailedListStatus = status;

        var reply = await _client.GetUserAsync(_server, "ghost", CancellationToken.None);

        Assert.Equal(HestiaCpReturnCode.NotExist, reply.Code);
        Assert.Equal(2, _panel.Commands.Count);
        Assert.False(_panel.Commands[0].ReturnCodeOnly);
        Assert.True(_panel.Commands[1].ReturnCodeOnly);
    }

    /// <summary>With the return code switched on an error status is not a command failure, so it is raised.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task SuspendUserAsync_BadRequest400_ThrowsProtocolException()
    {
        _panel.ForcedStatus = HttpStatusCode.BadRequest;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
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

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>
    /// An HTTP error that is not an authentication failure is raised, and its message names
    /// neither the body nor a secret.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task AddUserAsync_ServerError_ThrowsWithoutRevealingAnything()
    {
        _panel.ForcedStatus = HttpStatusCode.InternalServerError;

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.AddUserAsync(
                _server,
                "acme",
                "Secret-Pass-1",
                "owner@client.example.test",
                "default",
                null,
                CancellationToken.None));

        Assert.Contains("500", failure.Message);
        Assert.DoesNotContain("Secret-Pass-1", failure.Message);
        Assert.DoesNotContain(FakeHestiaPanel.AccessKey, failure.Message);
        Assert.DoesNotContain("unavailable", failure.Message);
    }

    /// <summary>A refused connection reaches the caller as the plugin's own error: the outcome is unknown.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task SuspendUserAsync_ConnectionRefused_Propagates()
    {
        _panel.Failure = new HttpRequestException("connection refused");

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _client.SuspendUserAsync(_server, "acme", CancellationToken.None));
    }

    /// <summary>A cancelled call throws as cancellation.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task SuspendUserAsync_Cancelled_ThrowsOperationCanceled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _client.SuspendUserAsync(_server, "acme", cancelled.Token));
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
}
