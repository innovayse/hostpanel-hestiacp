namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>One command the plugin sent to the fake panel, captured for assertions.</summary>
/// <param name="Uri">The full address the request went to.</param>
/// <param name="Command">The value of the <c>cmd</c> field.</param>
/// <param name="Arguments">The values of the numbered argument fields, in order.</param>
/// <param name="ReturnCodeOnly">Whether the request asked for the return code only.</param>
/// <param name="Hash">The value of the <c>hash</c> field, or <see langword="null"/> when there was none.</param>
/// <param name="Body">The raw request body.</param>
internal sealed record RecordedCommand(
    Uri Uri,
    string Command,
    IReadOnlyList<string> Arguments,
    bool ReturnCodeOnly,
    string? Hash,
    string Body);
