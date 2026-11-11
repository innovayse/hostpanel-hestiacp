using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>What every operation does when the panel fails or the call is cancelled: the failure propagates, so the host retries.</summary>
public class HestiaCpFailureTests
{
    /// <summary>The operations that act on an existing account, by the name a test case gives them.</summary>
    public static readonly TheoryData<string> Operations =
    [
        nameof(IProvisioningPanelPlugin.SuspendAccountAsync),
        nameof(IProvisioningPanelPlugin.UnsuspendAccountAsync),
        nameof(IProvisioningPanelPlugin.TerminateAccountAsync),
        nameof(IProvisioningPanelPlugin.ChangePackageAsync),
        nameof(IProvisioningPanelPlugin.ChangePasswordAsync),
        nameof(IProvisioningPanelPlugin.GetUsageAsync),
        nameof(IProvisioningPanelPlugin.ListAccountsAsync),
    ];

    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>A server error is an exception for every operation, never a refusal or a success.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_ServerError_Throws(string operation)
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedStatus = HttpStatusCode.BadGateway;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(() => Run(operation, CancellationToken.None));
        Assert.DoesNotContain(_harness.Logger.Lines, line => line.Contains(FakeHestiaPanel.AccessKey, StringComparison.Ordinal));
    }

    /// <summary>A return code HestiaCP does not document is an exception for every operation, so the host retries.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_UndocumentedReturnCode_Throws(string operation)
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedBody = "99";

        await Assert.ThrowsAsync<HestiaCpProtocolException>(() => Run(operation, CancellationToken.None));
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

    /// <summary>An undocumented return code on a create is an exception, and no user is left behind.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_UndocumentedReturnCode_Throws()
    {
        _harness.Panel.ForcedBody = "99";

        await Assert.ThrowsAsync<HestiaCpProtocolException>(() => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None));
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A password with a control character is refused as a rejected password and never reaches the panel.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePassword_ControlCharacter_RefusesWithoutARequest()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.ChangePasswordAsync(new PanelChangePasswordContext(_harness.Server, PluginHarness.ServiceOf("acme"), "bad\npass"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>An access key with a control character is rejected without a request and without an exception.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_ControlCharacterInKey_RefusesAsAccessDeniedWithoutARequest()
    {
        var context = new PanelSuspendContext(PluginHarness.Connection("KEY\r\nX:secret"), PluginHarness.ServiceOf("acme"), "overdue");

        var result = await _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>An account reference with a control character is refused without a request.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task Suspend_ControlCharacterInReference_RefusesWithoutARequest()
    {
        var context = new PanelSuspendContext(_harness.Server, PluginHarness.ServiceOf("ac\nme"), "overdue");

        var result = await _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>Runs one operation on the account <c>acme</c>.</summary>
    /// <param name="operation">The operation name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the operation does.</returns>
    private Task Run(string operation, CancellationToken ct)
    {
        var service = PluginHarness.ServiceOf("acme");
        var plugin = _harness.Plugin;
        return operation switch
        {
            nameof(IProvisioningPanelPlugin.SuspendAccountAsync) => plugin.SuspendAccountAsync(new PanelSuspendContext(_harness.Server, service, "overdue"), ct),
            nameof(IProvisioningPanelPlugin.UnsuspendAccountAsync) => plugin.UnsuspendAccountAsync(_harness.AccountOf("acme"), ct),
            nameof(IProvisioningPanelPlugin.TerminateAccountAsync) => plugin.TerminateAccountAsync(new PanelTerminateContext(_harness.Server, service, "cancelled"), ct),
            nameof(IProvisioningPanelPlugin.ChangePackageAsync) => plugin.ChangePackageAsync(new PanelChangePackageContext(_harness.Server, service, new PanelPackage("premium")), ct),
            nameof(IProvisioningPanelPlugin.ChangePasswordAsync) => plugin.ChangePasswordAsync(new PanelChangePasswordContext(_harness.Server, service, "New-Pass-123"), ct),
            nameof(IProvisioningPanelPlugin.GetUsageAsync) => plugin.GetUsageAsync(_harness.AccountOf("acme"), ct),
            nameof(IProvisioningPanelPlugin.ListAccountsAsync) => plugin.ListAccountsAsync(new PanelListAccountsContext(_harness.Server, null), ct),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown operation."),
        };
    }
}
