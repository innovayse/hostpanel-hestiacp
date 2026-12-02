using System.Text;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>A read-only stream that delivers some text and then waits for a byte that never comes.</summary>
internal sealed class StallingBodyStream : Stream
{
    /// <summary>Completes when the stream has started to wait.</summary>
    private readonly TaskCompletionSource _stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The bytes still to deliver before the stall.</summary>
    private byte[] _remaining;

    /// <summary>Initializes the stream.</summary>
    /// <param name="start">The text delivered before the stall.</param>
    public StallingBodyStream(string start)
    {
        _remaining = Encoding.UTF8.GetBytes(start);
    }

    /// <summary>Gets a task that completes when the stream has started to wait.</summary>
    public Task Stalled => _stalled.Task;

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_remaining.Length == 0)
        {
            _stalled.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        var count = Math.Min(buffer.Length, _remaining.Length);
        _remaining.AsMemory(0, count).CopyTo(buffer);
        _remaining = _remaining[count..];
        return count;
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Flush()
    {
        // Nothing is buffered.
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
