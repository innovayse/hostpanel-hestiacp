using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest as written in the repository.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ReadManifestText(), Options)!;
    }

    /// <summary>
    /// The manifest declares version 2, a provisioning plugin published by Innovayse, under the id the code uses.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPluginByInnovayse()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal("hestiacp", manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest promises the panel, login and package listing capabilities, and the entry point really implements
    /// the contracts.
    /// </summary>
    [Fact]
    public void Manifest_PromisesThePanelCapabilitiesTheCodeHas()
    {
        var manifest = Load();

        Assert.Equal(
            new[]
            {
                PluginCapabilities.ProvisioningPanel,
                PluginCapabilities.ProvisioningPanelLogin,
                PluginCapabilities.ProvisioningPanelPackages,
            },
            manifest.Capabilities.ToArray());
        Assert.True(typeof(IProvisioningPanelPlugin).IsAssignableFrom(typeof(HestiaCpProvisioningProvider)));
        Assert.True(typeof(IProvisioningPanelLoginPlugin).IsAssignableFrom(typeof(HestiaCpProvisioningProvider)));
        Assert.True(typeof(IProvisioningPanelPackagesPlugin).IsAssignableFrom(typeof(HestiaCpProvisioningProvider)));
    }

    /// <summary>The server module list is valid and names the module the code serves.</summary>
    [Fact]
    public void Manifest_ListsTheServerModuleTheCodeServes()
    {
        var manifest = Load();

        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
        Assert.Equal(new[] { "hestiacp" }, manifest.ServerModules.ToArray());
    }

    /// <summary>
    /// The server comes in every call, so the plugin has no setting of its own and the manifest declares none.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresNoSettings()
    {
        Assert.Empty(Load().GetSettings());
    }

    /// <summary>The entry point names the plugin class.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePluginClass()
    {
        var manifest = Load();

        var type = typeof(HestiaCpProvisioningProvider).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(HestiaCpProvisioningProvider), type);
        Assert.True(typeof(IProvisioningPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The plugin has one public constructor the host can satisfy: the configuration, a logger and the transport, the
    /// three things the host composes for a provisioning plugin.
    /// </summary>
    [Fact]
    public void Plugin_HasOnePublicConstructorTheHostCanSatisfy()
    {
        var constructor = Assert.Single(typeof(HestiaCpProvisioningProvider).GetConstructors());

        var parameters = constructor.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

        Assert.Equal(
            new[]
            {
                typeof(Microsoft.Extensions.Configuration.IConfiguration),
                typeof(Microsoft.Extensions.Logging.ILogger<HestiaCpProvisioningProvider>),
                typeof(IPanelTransport),
            },
            parameters);
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(HestiaCpProvisioningProvider).Assembly.GetReferencedAssemblies().Single(
            name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version!.Major);
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(HestiaCpProvisioningProvider).Assembly.GetName().Version!;

        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString()!);

        var path = RepositoryFiles.ProjectFile(icon!);
        Assert.True(File.Exists(path), "The icon named by plugin.json must exist in the project.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = System.Xml.Linq.XDocument.Load(path).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[]
        {
            "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(
                    attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {attribute.Name.LocalName} is not allowed.");

                var name = attribute.Name;
                if (name.LocalName != "xmlns" && name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    /// <summary>
    /// The plugin reads <c>PanelCreateAccountContext.ProductOptions</c>, which SDK 3.19.0 adds, so it needs host 0.12.0,
    /// the first release that fills it, and names the SDK it is built on in <c>sdkPackageVersion</c>. On an older host
    /// the product options would never arrive and the plugin would silently ignore the products' choices.
    /// </summary>
    [Fact]
    public void Manifest_MinHostVersion_IsTheFirstHostThatShipsTheSdkTheCodeIsBuiltOn()
    {
        var manifest = Load();

        Assert.Equal("0.12.0", manifest.MinHostVersion);
        Assert.Equal("3.19.0", manifest.SdkPackageVersion);
    }

    /// <summary>
    /// The entry class is named like its siblings, <c>&lt;Name&gt;ProvisioningProvider</c>, and builds on the SDK's
    /// provisioning base class.
    /// </summary>
    [Fact]
    public void Plugin_IsAProvisioningProviderOnTheSdkBase()
    {
        Assert.Equal("HestiaCpProvisioningProvider", typeof(HestiaCpProvisioningProvider).Name);
        Assert.True(typeof(global::Hostpanel.Sdk.Base.ProvisioningProviderBase).IsAssignableFrom(
                typeof(HestiaCpProvisioningProvider)));
    }
}
