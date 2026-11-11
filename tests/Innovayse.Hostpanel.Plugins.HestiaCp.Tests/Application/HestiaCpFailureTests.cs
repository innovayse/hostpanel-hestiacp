using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// What every operation does when the panel fails or the call is cancelled: the failure
/// propagates, so the host retries.
/// </summary>
public sealed class HestiaCpFailureTests
{
    /// <summary>The password the change password operation sends.</summary>
    private const string NewPassword = "New-Pass-123";

    /// <summary>The operations that act on an existing account, by the name a test case gives them.</summary>
    private static readonly string[] OperationNames =
    [
        nameof(IProvisioningPanelPlugin.SuspendAccountAsync),
        nameof(IProvisioningPanelPlugin.UnsuspendAccountAsync),
        nameof(IProvisioningPanelPlugin.TerminateAccountAsync),
        nameof(IProvisioningPanelPlugin.ChangePackageAsync),
        nameof(IProvisioningPanelPlugin.ChangePasswordAsync),
        nameof(IProvisioningPanelPlugin.GetUsageAsync),
        nameof(IProvisioningPanelPlugin.ListAccountsAsync),
    ];

    /// <summary>Each operation, as the name a test case gives it.</summary>
    public static readonly TheoryData<string> Operations = OperationData();

    /// <summary>Every operation with each server error status the tests raise.</summary>
    public static readonly TheoryData<string, HttpStatusCode> ServerErrors = Combine(
        HttpStatusCode.InternalServerError, HttpStatusCode.ServiceUnavailable);

    /// <summary>
    /// Every operation with the return codes that are not outcomes: in use, broken, busy, and one nobody documents.
    /// </summary>
    public static readonly TheoryData<string, string> NonOutcomeCodes = Combine("7", "12", "14", "15", "19", "99");

    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>
    /// A server error, 500 or 503, is an exception for every operation, never a refusal or a success, and no secret is
    /// in its message or the log.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="status">The HTTP status the server answers.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [MemberData(nameof(ServerErrors))]
    public async Task Operation_ServerError_ThrowsWithoutSecrets(string operation, HttpStatusCode status)
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedStatus = status;

        var failure = await Assert.ThrowsAsync<HestiaCpProtocolException>(() => Run(operation, CancellationToken.None));

        Assert.DoesNotContain(FakeHestiaPanel.AccessKey, failure.Message);
        Assert.DoesNotContain(NewPassword, failure.Message);
        Assert.DoesNotContain(
            _harness.Logger.Lines,
            line => line.Contains(FakeHestiaPanel.AccessKey, StringComparison.Ordinal) || line.Contains(
                NewPassword, StringComparison.Ordinal));
    }

    /// <summary>
    /// A return code that says nothing about the account, a busy or broken server, an object in use or a disabled API,
    /// is an exception for every operation, so the host retries.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="code">The return code the panel prints.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [MemberData(nameof(NonOutcomeCodes))]
    public async Task Operation_CodeThatIsNotAnOutcome_Throws(string operation, string code)
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedBody = code;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(() => Run(operation, CancellationToken.None));
    }

    /// <summary>A disabled API, return code 21, is raised as a rejected key for every operation.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_ApiDisabled_ThrowsAccessRejected(string operation)
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedBody = "21";

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(() => Run(operation, CancellationToken.None));
    }

    /// <summary>A refused API call, return code 22, is raised as a rejected key for every operation.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_ApiAccessDenied_ThrowsAccessRejected(string operation)
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedBody = "22";

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(() => Run(operation, CancellationToken.None));
    }

    /// <summary>A cancelled call throws as cancellation for every operation.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_Cancelled_ThrowsOperationCanceled(string operation)
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(operation, cancelled.Token));
    }

    /// <summary>
    /// An undocumented return code while the domain is added is an exception and the new user is left as it is, without
    /// its domain and without a delete, so the retry finds it and finishes the account.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_UndocumentedReturnCodeAddingTheDomain_ThrowsAndLeavesTheUserForTheRetry()
    {
        _harness.Panel.ForcedCodes["v-add-domain"] = 99;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None));

        Assert.Empty(_harness.Panel.FindUser("acme")!.Domains);
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-delete-user");

        _harness.Panel.ForcedCodes.Clear();
        var retry = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(new[] { "acme.example.test" }, _harness.Panel.FindUser("acme")!.Domains);
    }

    /// <summary>
    /// A password with a control character is refused as a rejected password and never reaches the panel.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePassword_ControlCharacter_RefusesWithoutARequest()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(_harness.Server, PluginHarness.ServiceOf("acme"), "bad\npass"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>An access key with a control character is raised as a rejected key, without a request.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_ControlCharacterInKey_ThrowsAccessRejectedWithoutARequest()
    {
        var context = new PanelSuspendContext(
            PluginHarness.Connection("KEY\r\nX:secret"), PluginHarness.ServiceOf("acme"), "overdue");

        var failure = await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None));

        Assert.DoesNotContain("secret", failure.Message);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>
    /// An account reference with a control character names no account the panel could hold: it is NotFound, and a
    /// terminate of it is already done, without a request.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ControlCharacterInReference_IsNotFoundWithoutARequest()
    {
        var service = PluginHarness.ServiceOf("ac\nme");

        var suspend = await _harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(_harness.Server, service, "overdue"), CancellationToken.None);
        var usage = await _harness.Plugin.GetUsageAsync(
            new PanelAccountContext(_harness.Server, service), CancellationToken.None);
        var terminate = await _harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(_harness.Server, service, "cancelled"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, suspend.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, usage.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, terminate.Outcome);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>
    /// A package name with a control character is refused as an unknown package on a package change,
    /// without a request to the panel.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_ControlCharacterInPackage_RefusesAsPackageUnknownWithoutARequest()
    {
        var result = await _harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(
                _harness.Server, PluginHarness.ServiceOf("acme"), new PanelPackage("pre\nmium")),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>
    /// A plan limit, return code 8, and a full disk, return code 13, are refused as a reached
    /// limit when a user is created.
    /// </summary>
    /// <param name="code">The return code the panel answers to the new user.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(8)]
    [InlineData(13)]
    public async Task CreateAccount_LimitCodes_RefuseAsLimitReached(int code)
    {
        _harness.Panel.ForcedCodes["v-add-user"] = code;

        var result = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
    }

    /// <summary>
    /// A domain the panel already holds, return code 4 for the add, is refused as an invalid domain and
    /// the new user is removed.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_DomainAlreadyHeld_RefusesAsDomainInvalidAndRemovesTheUser()
    {
        _harness.Panel.AddUser("other", domain: "acme.example.test");

        var result = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>
    /// A server port outside the range of TCP ports is a wrong server setting, raised before any request.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_PortOutOfRange_ThrowsServerSettingException()
    {
        var server = PluginHarness.Connection(FakeHestiaPanel.AccessKey) with { Port = 70000 };

        await Assert.ThrowsAsync<HestiaCpServerSettingException>(
            () => _harness.Plugin.SuspendAccountAsync(
                new PanelSuspendContext(server, PluginHarness.ServiceOf("acme"), "overdue"), CancellationToken.None));
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>The plugin cannot be built without the host's transport, a logger or a clock.</summary>
    [Fact]
    public void Constructor_NullDependency_Throws()
    {
        var transport = new FakePanelTransport(_harness.Panel);

        Assert.Throws<ArgumentNullException>(
            () => new HestiaCpProvisioningPlugin(null!, _harness.Logger, TimeProvider.System));
        Assert.Throws<ArgumentNullException>(
            () => new HestiaCpProvisioningPlugin(transport, null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>(() => new HestiaCpProvisioningPlugin(transport, _harness.Logger, null!));
    }

    /// <summary>Lists the operations as theory data.</summary>
    /// <returns>One row per operation.</returns>
    private static TheoryData<string> OperationData()
    {
        var data = new TheoryData<string>();
        foreach (var operation in OperationNames)
        {
            data.Add(operation);
        }

        return data;
    }

    /// <summary>Pairs every operation with every value.</summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="values">The values.</param>
    /// <returns>One row per operation and value.</returns>
    private static TheoryData<string, T> Combine<T>(params T[] values)
    {
        var data = new TheoryData<string, T>();
        foreach (var operation in OperationNames)
        {
            foreach (var value in values)
            {
                data.Add(operation, value);
            }
        }

        return data;
    }

    /// <summary>Runs one operation on the account <c>acme</c>.</summary>
    /// <param name="operation">The operation name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the operation does.</returns>
    private Task Run(string operation, CancellationToken ct)
    {
        var server = _harness.Server;
        var service = PluginHarness.ServiceOf("acme");
        var account = _harness.AccountOf("acme");
        var suspend = new PanelSuspendContext(server, service, "overdue");
        var terminate = new PanelTerminateContext(server, service, "cancelled");
        var package = new PanelChangePackageContext(server, service, new PanelPackage("premium"));
        var password = new PanelChangePasswordContext(server, service, NewPassword);
        var list = new PanelListAccountsContext(server, null);
        var plugin = _harness.Plugin;
        return operation switch
        {
            nameof(IProvisioningPanelPlugin.SuspendAccountAsync) => plugin.SuspendAccountAsync(suspend, ct),
            nameof(IProvisioningPanelPlugin.UnsuspendAccountAsync) => plugin.UnsuspendAccountAsync(account, ct),
            nameof(IProvisioningPanelPlugin.TerminateAccountAsync) => plugin.TerminateAccountAsync(terminate, ct),
            nameof(IProvisioningPanelPlugin.ChangePackageAsync) => plugin.ChangePackageAsync(package, ct),
            nameof(IProvisioningPanelPlugin.ChangePasswordAsync) => plugin.ChangePasswordAsync(password, ct),
            nameof(IProvisioningPanelPlugin.GetUsageAsync) => plugin.GetUsageAsync(account, ct),
            nameof(IProvisioningPanelPlugin.ListAccountsAsync) => plugin.ListAccountsAsync(list, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown operation."),
        };
    }
}
