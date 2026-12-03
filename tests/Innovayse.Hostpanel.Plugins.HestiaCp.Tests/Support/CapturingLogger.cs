using Innovayse.Hostpanel.Plugins.HestiaCp.Application;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// A logger that keeps every formatted line and exception, so a test can prove what the plugin does not log.
/// </summary>
internal sealed class CapturingLogger : ILogger<HestiaCpProvisioningProvider>
{
    /// <summary>Gets every log line, formatted, with the text of its exception appended.</summary>
    public List<string> Lines { get; } = [];

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState,
        Exception?,
        string> formatter)
    {
        Lines.Add(formatter(state, exception) + (exception is null ? string.Empty : " " + exception));
    }
}
