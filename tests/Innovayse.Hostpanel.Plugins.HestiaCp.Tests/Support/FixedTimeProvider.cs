namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>A clock that always reads the same moment, so a test knows the time the plugin stamps.</summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    /// <summary>The moment the clock reads.</summary>
    private readonly DateTimeOffset _now;

    /// <summary>Initializes the clock.</summary>
    /// <param name="now">The moment the clock reads.</param>
    public FixedTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
