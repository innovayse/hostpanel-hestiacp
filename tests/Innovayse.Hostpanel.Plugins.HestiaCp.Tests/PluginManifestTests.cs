using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.HestiaCp.Application;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public class PluginManifestTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    private static readonly Regex TagPattern = new("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant);

    /// <summary>Loads the manifest copied next to the test assembly.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));
        return JsonSerializer.Deserialize<PluginManifest>(text, Options)!;
    }

    /// <summary>The manifest declares version 2, a provisioning plugin published by Innovayse, under the id the code uses.</summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPluginByInnovayse()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(HestiaCpProvisioningPlugin.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>The manifest promises the panel capability, and the entry point really is a panel plugin.</summary>
    [Fact]
    public void Manifest_PromisesThePanelCapabilityTheCodeHas()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.ProvisioningPanel }, manifest.Capabilities.ToArray());
        Assert.True(typeof(IProvisioningPanelPlugin).IsAssignableFrom(typeof(HestiaCpProvisioningPlugin)));
    }

    /// <summary>The server module list is valid and names the module the code serves.</summary>
    [Fact]
    public void Manifest_ListsTheServerModuleTheCodeServes()
    {
        var manifest = Load();

        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
        Assert.Equal(new[] { HestiaCpProvisioningPlugin.ServerModuleId }, manifest.ServerModules.ToArray());
    }

    /// <summary>The server comes in every call, so the plugin has no setting of its own and the manifest declares none.</summary>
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

        var type = typeof(HestiaCpProvisioningPlugin).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(HestiaCpProvisioningPlugin), type);
        Assert.True(typeof(IProvisioningPlugin).IsAssignableFrom(type));
    }

    /// <summary>The plugin has one public constructor the host can satisfy: the transport and a logger, nothing else.</summary>
    [Fact]
    public void Plugin_HasOnePublicConstructorTheHostCanSatisfy()
    {
        var constructor = Assert.Single(typeof(HestiaCpProvisioningPlugin).GetConstructors());

        Assert.Equal(new[] { typeof(IPanelTransport), typeof(Microsoft.Extensions.Logging.ILogger<HestiaCpProvisioningPlugin>) }, constructor.GetParameters().Select(p => p.ParameterType).ToArray());
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(HestiaCpProvisioningPlugin).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version!.Major);
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(HestiaCpProvisioningPlugin).Assembly.GetName().Version!;

        Assert.Equal(Version.Parse(Load().Version), new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var tags = manifest.RootElement.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern, tag));
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships
    /// and is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString()!);

        var path = Path.Combine(AppContext.BaseDirectory, icon!);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = System.Xml.Linq.XDocument.Load(path).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[] { "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set" };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase), $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName != "xmlns" && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
