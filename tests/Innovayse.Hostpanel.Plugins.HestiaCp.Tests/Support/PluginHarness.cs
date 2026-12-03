using Hostpanel.Sdk.Plugins.Provisioning;
using Microsoft.Extensions.Configuration;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>The plugin wired to the fake panel, with builders for the contexts the host would send.</summary>
internal sealed class PluginHarness
{
    /// <summary>The password the create contexts carry. Synthetic.</summary>
    public const string Password = "Correct-Horse-9";

    /// <summary>The moment the harness clock reads.</summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Initializes the harness with a fresh fake panel and a plugin that reaches it.</summary>
    public PluginHarness()
    {
        Plugin = new HestiaCpProvisioningProvider(
            new ConfigurationBuilder().Build(), Logger, new FakePanelTransport(Panel), new FixedTimeProvider(Now));
    }

    /// <summary>Gets the fake panel.</summary>
    public FakeHestiaPanel Panel { get; } = new();

    /// <summary>Gets the logger the plugin writes to.</summary>
    public CapturingLogger Logger { get; } = new();

    /// <summary>Gets the plugin under test.</summary>
    public HestiaCpProvisioningProvider Plugin { get; }

    /// <summary>Gets the server connection the host would send, holding the fake's access key.</summary>
    public PanelServerConnection Server { get; } = Connection(FakeHestiaPanel.AccessKey);

    /// <summary>Builds a server connection.</summary>
    /// <param name="accessHash">The access key, or <see langword="null"/> for a server with none saved.</param>
    /// <returns>The connection: HTTPS, the default port, a synthetic host name.</returns>
    public static PanelServerConnection Connection(string? accessHash)
    {
        return new PanelServerConnection(
            1,
            "test-server",
            "panel.example.test",
            null,
            null,
            true,
            null,
            accessHash,
            null);
    }

    /// <summary>Builds the service of an existing account.</summary>
    /// <param name="reference">The account reference the create returned.</param>
    /// <returns>The service.</returns>
    public static PanelService ServiceOf(string reference)
    {
        return new PanelService(7, reference);
    }

    /// <summary>Builds the context of an operation on an existing account.</summary>
    /// <param name="reference">The account reference.</param>
    /// <returns>The context.</returns>
    public PanelAccountContext AccountOf(string reference)
    {
        return new PanelAccountContext(Server, ServiceOf(reference));
    }

    /// <summary>Builds the context of a create.</summary>
    /// <param name="username">The user name the host chose.</param>
    /// <param name="package">The package name.</param>
    /// <param name="domain">The primary domain.</param>
    /// <param name="email">The client's e-mail address, or <see langword="null"/> when the host has none.</param>
    /// <param name="password">The password the host chose.</param>
    /// <param name="options">The product options the host sends, or <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    public PanelCreateAccountContext CreateContext(
        string username = "acme",
        string package = "default",
        string domain = "acme.example.test",
        string? email = "owner@client.example.test",
        string password = Password,
        IReadOnlyDictionary<string, string>? options = null)
    {
        return new PanelCreateAccountContext(
            Server,
            new PanelService(7, null),
            new PanelClientRef("client-1", email, "Acme Owner"),
            new PanelPackage(package),
            domain,
            username,
            password)
        {
            ProductOptions = options,
        };
    }

    /// <summary>Builds the context of a package change.</summary>
    /// <param name="reference">The account reference.</param>
    /// <param name="package">The package name.</param>
    /// <param name="options">The product options the host sends, or <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    public PanelChangePackageContext ChangePackageContext(
        string reference, string package, IReadOnlyDictionary<string, string>? options = null)
    {
        return new PanelChangePackageContext(Server, ServiceOf(reference), new PanelPackage(package))
        {
            ProductOptions = options,
        };
    }
}
