using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Application;

/// <summary>The shell of a product on a package change: set when it differs, left alone when it does not.</summary>
public sealed class HestiaCpPackageShellTests
{
    /// <summary>The plugin wired to a fresh fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds the product options of a test.</summary>
    /// <param name="shell">The shell the product names.</param>
    /// <returns>The options.</returns>
    private static Dictionary<string, string> Shell(string shell)
    {
        return new Dictionary<string, string> { ["shell"] = shell };
    }

    /// <summary>A package change to a product with a shell moves the user and sets the shell.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_ProductWithAShell_MovesTheUserAndSetsTheShell()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.ChangePackageAsync(
            _harness.ChangePackageContext("acme", "premium", Shell("bash")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var user = _harness.Panel.FindUser("acme")!;
        Assert.Equal("premium", user.Package);
        Assert.Equal("bash", user.Shell);
    }

    /// <summary>The same package and the same shell is already done, and nothing is written.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_PackageAndShellAlreadySet_IsAlreadyDone()
    {
        _harness.Panel.AddUser("acme", "premium").Shell = "bash";

        var result = await _harness.Plugin.ChangePackageAsync(
            _harness.ChangePackageContext("acme", "premium", Shell("bash")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.DoesNotContain(
            _harness.Panel.Commands,
            command => command.Command is "v-change-user-shell" or "v-change-user-package");
    }

    /// <summary>The package is right but the shell is not: only the shell is written, and the package list is not read.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_OnlyTheShellDiffers_SetsOnlyTheShell()
    {
        _harness.Panel.AddUser("acme", "premium");

        var result = await _harness.Plugin.ChangePackageAsync(
            _harness.ChangePackageContext("acme", "premium", Shell("bash")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("bash", _harness.Panel.FindUser("acme")!.Shell);
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-change-user-package");
    }

    /// <summary>A shell the panel does not list is refused before the package moves.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_UnlistedShell_RefusesBeforeTheUserMoves()
    {
        _harness.Panel.AddUser("acme");

        var result = await _harness.Plugin.ChangePackageAsync(
            _harness.ChangePackageContext("acme", "premium", Shell("zsh")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal("default", _harness.Panel.FindUser("acme")!.Package);
    }

    /// <summary>A shell the panel refuses after the package moved is a refusal; the repeat only sets the shell.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_ShellRefusedAfterThePackageMoved_CanBeRepeated()
    {
        _harness.Panel.AddUser("acme");
        _harness.Panel.ForcedCodes["v-change-user-shell"] = 2;
        var context = _harness.ChangePackageContext("acme", "premium", Shell("bash"));

        var first = await _harness.Plugin.ChangePackageAsync(context, CancellationToken.None);
        _harness.Panel.ForcedCodes.Clear();
        var repeat = await _harness.Plugin.ChangePackageAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, first.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, repeat.Outcome);
        Assert.Equal("bash", _harness.Panel.FindUser("acme")!.Shell);
    }

    /// <summary>A malformed product option refuses the change before any request.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_MalformedOption_RefusesWithoutARequest()
    {
        var result = await _harness.Plugin.ChangePackageAsync(
            _harness.ChangePackageContext("acme", "premium", Shell("/bin/bash")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(_harness.Panel.Commands);
    }

    /// <summary>A product without a shell leaves the user's shell as it is.</summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ChangePackage_ProductWithoutAShell_KeepsTheShell()
    {
        _harness.Panel.AddUser("acme").Shell = "bash";

        await _harness.Plugin.ChangePackageAsync(
            _harness.ChangePackageContext("acme", "premium"), CancellationToken.None);

        Assert.Equal("bash", _harness.Panel.FindUser("acme")!.Shell);
        Assert.DoesNotContain(_harness.Panel.Commands, command => command.Command == "v-change-user-shell");
    }
}
