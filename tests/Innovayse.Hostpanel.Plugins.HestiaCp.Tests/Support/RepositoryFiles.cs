using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// Reads the files of the repository as written in the source tree, for the tests that check what ships.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>The folder of the plugin project, below the repository root.</summary>
    private const string PluginProject = "Innovayse.Hostpanel.Plugins.HestiaCp";

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Gives the path of a file of the plugin project as written in the repository.</summary>
    /// <param name="relative">The path below the project folder, with forward slashes.</param>
    /// <returns>The full path.</returns>
    public static string ProjectFile(string relative)
    {
        return Path.Combine(Root(), "src", PluginProject, relative);
    }

    /// <summary>Reads the text of the manifest as written in the repository.</summary>
    /// <returns>The content of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return File.ReadAllText(ProjectFile("plugin.json"));
    }

    /// <summary>Reads the manifest as written in the repository.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }
}
