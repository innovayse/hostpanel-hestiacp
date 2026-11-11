using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover image in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its
/// rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The largest screenshot the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The width every cover and screenshot of this plugin is rendered at, in pixels; the SVG sources in <c>design</c>
    /// use the same size.
    /// </summary>
    private const int ImageWidth = 1600;

    /// <summary>The height every cover and screenshot of this plugin is rendered at, in pixels.</summary>
    private const int ImageHeight = 1000;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "hestiacp-cover.webp";

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>Reads the tags of the manifest as written in the repository.</summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The cover is a real WebP image inside the marketplace limits, in the folder that ships in the package.
    /// </summary>
    [Fact]
    public void Cover_IsARealWebpImageWithinTheMarketplaceLimits()
    {
        var path = Path.Combine(RepositoryFiles.Root(), "screenshots", CoverFile);
        var bytes = File.ReadAllBytes(path);
        var size = WebpHeader.ReadSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.NotNull(size);
        Assert.Equal(ImageWidth, size!.Value.Width);
        Assert.Equal(ImageHeight, size.Value.Height);
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP inside the marketplace limits, there are at most ten, and
    /// each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AreWithinTheMarketplaceLimitsAndHaveSources()
    {
        const int maxScreenshots = 10;
        var files = Directory.GetFiles(Path.Combine(RepositoryFiles.Root(), "screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, maxScreenshots);
        foreach (var file in files)
        {
            var bytes = File.ReadAllBytes(file);
            var size = WebpHeader.ReadSize(bytes);

            Assert.InRange(bytes.Length, 1, MaxImageBytes);
            Assert.NotNull(size);
            Assert.Equal(ImageWidth, size!.Value.Width);
            Assert.Equal(ImageHeight, size.Value.Height);
            Assert.True(File.Exists(Path.Combine(RepositoryFiles.Root(), "design",
                Path.GetFileNameWithoutExtension(file) + ".svg")), file + " needs its SVG source");
        }
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_HasItsSvgSource()
    {
        var path = Path.Combine(RepositoryFiles.Root(), "design", "hestiacp-cover.svg");

        Assert.True(File.Exists(path));
        Assert.Contains("<svg", File.ReadAllText(path), StringComparison.Ordinal);
    }
}
