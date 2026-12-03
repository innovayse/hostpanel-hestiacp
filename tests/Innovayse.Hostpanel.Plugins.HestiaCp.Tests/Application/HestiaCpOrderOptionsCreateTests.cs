using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// What a create does with the certificate, the server address and the shell of the product: the queued Let's Encrypt
/// certificate, the checks made before the first write, and the clean start after a refusal.
/// </summary>
public sealed class HestiaCpOrderOptionsCreateTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds the product options of a test.</summary>
    /// <param name="pairs">The option keys and values.</param>
    /// <returns>The options.</returns>
    private static Dictionary<string, string> Options(params (string Key, string Value)[] pairs)
    {
        return pairs.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    /// <summary>A new domain is queued for its certificate right after it is added, and only then.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_NewDomain_QueuesTheCertificateAfterTheDomain()
    {
        var result = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { "acme/acme.example.test" }, _harness.Panel.ScheduledCertificates);
        var names = _harness.Panel.Commands.Select(command => command.Command).ToArray();
        Assert.True(
            Array.IndexOf(names, "v-add-domain") < Array.IndexOf(names, "v-schedule-letsencrypt-domain"),
            "The certificate can only be queued for a domain that exists.");
        Assert.DoesNotContain("v-add-letsencrypt-domain", names);
        Assert.DoesNotContain("v-add-dns-domain", names);
        Assert.DoesNotContain("v-add-mail-domain", names);
    }

    /// <summary>A product that switches the certificate off queues none.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_CertificateSwitchedOff_QueuesNothing()
    {
        var context = _harness.CreateContext(options: Options(("letsEncrypt", "no")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(_harness.Panel.ScheduledCertificates);
    }

    /// <summary>
    /// A panel that cannot queue the certificate (no SSL support, a busy queue) does not take the account away: the
    /// create still succeeds and the reason is logged.
    /// </summary>
    /// <param name="code">The return code the panel answers.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData(11)]
    [InlineData(14)]
    [InlineData(3)]
    public async Task CreateAccount_CertificateCannotBeQueued_StillCreatesTheAccount(int code)
    {
        _harness.Panel.ForcedCodes["v-schedule-letsencrypt-domain"] = code;

        var result = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(_harness.Panel.FindUser("acme"));
        Assert.Contains(_harness.Logger.Lines, line => line.Contains("was not queued", StringComparison.Ordinal));
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-delete-user");
    }

    /// <summary>A call cancelled while the certificate is queued is cancellation, not a logged warning.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_CancelledWhileQueueingTheCertificate_ThrowsOperationCanceled()
    {
        using var cancelled = new CancellationTokenSource();
        _harness.Panel.CancelOnCommand = ("v-schedule-letsencrypt-domain", cancelled);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), cancelled.Token));
    }

    /// <summary>
    /// A domain added on a retry (the user was there, the domain was not) is queued as well; one that was already there
    /// is not queued again.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_RetryAddsTheDomain_QueuesItsCertificateOnce()
    {
        _harness.Panel.AddUser("acme");
        await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);
        await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(new[] { "acme/acme.example.test" }, _harness.Panel.ScheduledCertificates);
    }

    /// <summary>The address of the product is checked against the panel and the domain is added on it.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ListedAddress_AddsTheDomainOnIt()
    {
        _harness.Panel.AddIp("192.0.2.20");
        var context = _harness.CreateContext(options: Options(("ipAddress", "192.0.2.20")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("192.0.2.20", _harness.Panel.DomainAddresses["acme.example.test"]);
        var add = _harness.Panel.Commands.Single(command => command.Command == "v-add-domain");
        Assert.Equal(new[] { "acme", "acme.example.test", "192.0.2.20" }, add.Arguments);
    }

    /// <summary>An address the panel serves by its public (translated) address is accepted as the panel resolves it.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_TranslatedAddress_IsAccepted()
    {
        _harness.Panel.AddIp("10.0.0.5", nat: "198.51.100.5");
        var context = _harness.CreateContext(options: Options(("ipAddress", "198.51.100.5")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }

    /// <summary>
    /// An address the server does not have, or a dedicated one of another user, is refused before the user is made.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="reason">The reason the host gets.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData("192.0.2.99", PanelRefusalReason.AddressInvalid)]
    [InlineData("192.0.2.30", PanelRefusalReason.AddressTaken)]
    public async Task CreateAccount_UnusableAddress_RefusesBeforeAnyWrite(string address, PanelRefusalReason reason)
    {
        _harness.Panel.AddIp("192.0.2.30", dedicated: true);
        var context = _harness.CreateContext(options: Options(("ipAddress", address)));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(reason, result.Reason);
        Assert.Null(_harness.Panel.FindUser("acme"));
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command is "v-add-user" or "v-add-domain");
    }

    /// <summary>The shell of the product is set on the new user.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ListedShell_SetsItOnTheUser()
    {
        var context = _harness.CreateContext(options: Options(("shell", "bash")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("bash", _harness.Panel.FindUser("acme")!.Shell);
    }

    /// <summary>A shell the panel does not list is refused before the user is made.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_UnlistedShell_RefusesBeforeAnyWrite()
    {
        var context = _harness.CreateContext(options: Options(("shell", "zsh")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>
    /// A shell the panel lists but then refuses leaves no half account: the new user is removed and a retry starts clean.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ShellRefused_RemovesTheNewUserAndRefuses()
    {
        _harness.Panel.ForcedCodes["v-change-user-shell"] = 2;
        var context = _harness.CreateContext(options: Options(("shell", "bash")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Null(_harness.Panel.FindUser("acme"));
        Assert.Empty(_harness.Panel.ScheduledCertificates);

        _harness.Panel.ForcedCodes.Clear();
        var retry = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("bash", _harness.Panel.FindUser("acme")!.Shell);
    }

    /// <summary>When the user cannot be removed after a refused shell, the state is unknown and the call fails.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ShellRefusedAndRollbackFails_Throws()
    {
        _harness.Panel.ForcedCodes["v-change-user-shell"] = 2;
        _harness.Panel.ForcedCodes["v-delete-user"] = 10;
        var context = _harness.CreateContext(options: Options(("shell", "bash")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _harness.Plugin.CreateAccountAsync(context, CancellationToken.None));
    }

    /// <summary>An earlier attempt that stopped before the shell is finished on the retry; the account stays.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_RetryOfAnExistingUser_SetsTheShell()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        var context = _harness.CreateContext(options: Options(("shell", "bash")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal("bash", _harness.Panel.FindUser("acme")!.Shell);
    }

    /// <summary>A refused shell on a user that already existed is a refusal that leaves the user as it is.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_RetryShellRefused_KeepsTheExistingUser()
    {
        _harness.Panel.AddUser("acme", domain: "acme.example.test");
        _harness.Panel.ForcedCodes["v-change-user-shell"] = 2;
        var context = _harness.CreateContext(options: Options(("shell", "bash")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.NotNull(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A malformed option is refused before any request, with the reason that fits it.</summary>
    /// <param name="key">The option key.</param>
    /// <param name="value">The option value.</param>
    /// <param name="reason">The reason the host gets.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData("ipAddress", "not-an-address", PanelRefusalReason.AddressInvalid)]
    [InlineData("shell", "/bin/bash", PanelRefusalReason.Other)]
    [InlineData("letsEncrypt", "maybe", PanelRefusalReason.Other)]
    public async Task CreateAccount_MalformedOption_RefusesWithoutARequest(
        string key, string value, PanelRefusalReason reason)
    {
        var context = _harness.CreateContext(options: Options((key, value)));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(reason, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>A key the panel does not accept is raised while the options are checked, and nothing is made.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_OptionCheckWithAWrongKey_ThrowsAccessRejected()
    {
        var context = _harness.CreateContext(options: Options(("shell", "bash"))) with
        {
            Server = PluginHarness.Connection(FakeHestiaPanel.WrongAccessKey),
        };

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _harness.Plugin.CreateAccountAsync(context, CancellationToken.None));
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A panel that refuses the address list is a refusal the host can show, and nothing is made.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_AddressListRefused_RefusesBeforeAnyWrite()
    {
        _harness.Panel.ForcedCodes["v-list-sys-ips"] = 10;
        var context = _harness.CreateContext(options: Options(("ipAddress", "192.0.2.10")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A panel that refuses the shell list is a refusal the host can show, and nothing is made.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ShellListRefused_RefusesBeforeAnyWrite()
    {
        _harness.Panel.ForcedCodes["v-list-sys-shells"] = 10;
        var context = _harness.CreateContext(options: Options(("shell", "bash")));

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }
}
