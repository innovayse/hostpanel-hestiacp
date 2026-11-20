using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>
/// Creating an account: the user and its domain, the refusals, and the repeats and half finished
/// attempts the host retries.
/// </summary>
public sealed class HestiaCpCreateAccountTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>
    /// A new account is a user on the package with the domain, and the host gets the user name and the login page.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_NewUser_CreatesUserAndDomain()
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(package: "premium"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("acme", result.ProvisioningRef);
        Assert.Equal("https://panel.example.test:8083/login/", result.ControlPanelUrl);
        var user = _harness.Panel.FindUser("acme")!;
        Assert.Equal("premium", user.Package);
        Assert.Equal("owner@client.example.test", user.Email);
        Assert.Equal(PluginHarness.Password, user.Password);
        Assert.Equal(new[] { "acme.example.test" }, user.Domains);
    }

    /// <summary>
    /// No secret travels in the address of any request: the key and the password are in the body only.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_NewUser_KeepsSecretsOutOfTheAddress()
    {
        await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.All(_harness.Panel.Commands, command => Assert.Equal(string.Empty, command.Uri.Query));
        Assert.All(
            _harness.Panel.Commands, command => Assert.DoesNotContain(PluginHarness.Password, command.Uri.AbsoluteUri));
    }

    /// <summary>A package the panel does not have is refused before any user is created.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_UnknownPackage_RefusesAndCreatesNothing()
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(package: "missing"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A client with no e-mail address cannot get a user, and the panel is not even asked.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_NoEmail_RefusesWithoutCallingThePanel()
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(email: null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>A user name the panel finds invalid is refused as such.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_InvalidUserName_RefusesAsUsernameInvalid()
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(username: "Bad Name"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.UsernameInvalid, result.Reason);
    }

    /// <summary>A domain the panel refuses leaves no user behind, so a later attempt starts clean.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_DomainRefused_RemovesTheNewUserAndRefuses()
    {
        _harness.Panel.RefuseDomains = true;

        var result = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>
    /// After a refused domain removed the new user, the next attempt starts clean: it creates the user and the domain
    /// as the first one would, and answers Succeeded, not AlreadyApplied.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_RetryAfterARefusedDomain_CreatesTheAccount()
    {
        _harness.Panel.RefuseDomains = true;
        await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);
        _harness.Panel.RefuseDomains = false;

        var result = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("acme", result.ProvisioningRef);
        Assert.Single(_harness.Panel.FindUser("acme")!.Domains);
    }

    /// <summary>
    /// When the user cannot be removed after a refused domain, the state is unknown and the call
    /// fails instead of answering.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_DomainRefusedAndRollbackFails_Throws()
    {
        _harness.Panel.RefuseDomains = true;
        _harness.Panel.ForcedCodes["v-delete-user"] = 10;

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None));

        Assert.DoesNotContain(PluginHarness.Password, failure.Message);
    }

    /// <summary>
    /// A user that exists with its domain is the host's own earlier attempt: AlreadyApplied with that domain.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_UserExistsWithDomain_ReportsTheExistingAccount()
    {
        _harness.Panel.AddUser("acme", "default", "first.example.test");

        var result = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(domain: "other.example.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal("acme", result.ProvisioningRef);
        Assert.Equal("first.example.test", result.ExistingDomain);
        Assert.Equal(new[] { "first.example.test" }, _harness.Panel.FindUser("acme")!.Domains);
    }

    /// <summary>An earlier attempt that stopped after the user is finished by adding the domain.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_UserExistsWithoutDomain_AddsTheDomain()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal("acme.example.test", result.ExistingDomain);
        Assert.Equal(new[] { "acme.example.test" }, _harness.Panel.FindUser("acme")!.Domains);
    }

    /// <summary>A key the panel does not accept is an exception for a create, and nothing is made.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_WrongKey_ThrowsAccessRejected()
    {
        var context = _harness.CreateContext() with { Server = PluginHarness.Connection(FakeHestiaPanel.WrongAccessKey) };

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _harness.Plugin.CreateAccountAsync(context, CancellationToken.None));
        Assert.Null(_harness.Panel.FindUser("acme"));
    }

    /// <summary>A server with no saved key is an exception for a create, and nothing is sent.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_NoSavedKey_ThrowsAccessRejectedWithoutARequest()
    {
        var context = _harness.CreateContext() with { Server = PluginHarness.Connection(null) };

        await Assert.ThrowsAsync<HestiaCpAccessRejectedException>(
            () => _harness.Plugin.CreateAccountAsync(context, CancellationToken.None));
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>
    /// A retry of a finished create is answered as existing even after the package left the panel's list.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_RetryAfterThePackageLeftTheList_IsAlreadyApplied()
    {
        await _harness.Plugin.CreateAccountAsync(_harness.CreateContext(package: "premium"), CancellationToken.None);
        _harness.Panel.RemovePackage("premium");

        var retry = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(package: "premium"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal("acme.example.test", retry.ExistingDomain);
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-list-user-packages");
    }

    /// <summary>
    /// A panel that is busy while the domain is added is raised, and the user this call created is left
    /// for the retry, not removed.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_PanelBusyAddingTheDomain_ThrowsAndKeepsTheUser()
    {
        _harness.Panel.ForcedCodes["v-add-domain"] = 14;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None));

        Assert.NotNull(_harness.Panel.FindUser("acme"));
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-delete-user");
    }

    /// <summary>
    /// A call cancelled while the new user is being rolled back is cancellation, and no refusal is answered.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_CancelledDuringTheRollback_ThrowsOperationCanceled()
    {
        using var cancelled = new CancellationTokenSource();
        _harness.Panel.RefuseDomains = true;
        _harness.Panel.CancelOnCommand = ("v-delete-user", cancelled);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), cancelled.Token));
    }

    /// <summary>
    /// A package name, a client name or a contact address with a control character is refused before any request,
    /// each with its own reason.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ControlCharacterInPackageClientNameOrEmail_RefusesWithoutARequest()
    {
        var badPackage = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(package: "pre\nmium"), CancellationToken.None);
        var client = new PanelClientRef("client-1", "owner@client.example.test", "Acme\nOwner");
        var badName = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext() with { Client = client },
            CancellationToken.None);
        var badEmail = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(email: "owner@client.example.test\r\nBcc: x"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, badPackage.Reason);
        Assert.Equal(PanelRefusalReason.Other, badName.Reason);
        Assert.Equal(PanelRefusalReason.Other, badEmail.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>
    /// A panel that cannot be reached is an exception, because the outcome is unknown and the host retries.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_PanelUnreachable_Throws()
    {
        _harness.Panel.Failure = new HttpRequestException("connection refused");

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None));
    }

    /// <summary>
    /// A server error that is not the panel's API is an exception, and nothing the server said is in the log.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ServerError_Throws()
    {
        _harness.Panel.ForcedStatus = HttpStatusCode.BadGateway;

        await Assert.ThrowsAsync<HestiaCpProtocolException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), CancellationToken.None));
        Assert.DoesNotContain(
            _harness.Logger.Lines, line => line.Contains(PluginHarness.Password, StringComparison.Ordinal));
    }

    /// <summary>
    /// A domain that is not a well formed host name is refused as DomainInvalid before any request is made.
    /// </summary>
    /// <param name="domain">The domain.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("bad domain.example")]
    [InlineData("acme.example\n")]
    public async Task CreateAccount_InvalidDomain_RefusesAsDomainInvalidWithoutARequest(string domain)
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(domain: domain), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>
    /// A user name or a password with a control character is refused as such before any request is made.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_ControlCharacterInUserNameOrPassword_RefusesWithoutARequest()
    {
        var badName = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(username: "ac\nme"), CancellationToken.None);
        var badPassword = await _harness.Plugin.CreateAccountAsync(
            _harness.CreateContext(password: "bad\tpass"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.UsernameInvalid, badName.Reason);
        Assert.Equal(PanelRefusalReason.PasswordRejected, badPassword.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>A cancelled call throws as cancellation.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CreateAccount_Cancelled_ThrowsOperationCanceled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.CreateContext(), cancelled.Token));
    }
}
