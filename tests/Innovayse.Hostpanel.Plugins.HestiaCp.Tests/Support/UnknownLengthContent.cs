using System.Net;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// An HTTP body of a given size that is streamed and states no length, as a server sending chunked data does.
/// </summary>
internal sealed class UnknownLengthContent : HttpContent
{
    /// <summary>The size of one chunk written to the stream.</summary>
    private const int ChunkSize = 64 * 1024;

    /// <summary>The number of bytes the body holds.</summary>
    private readonly long _length;

    /// <summary>Initializes the body.</summary>
    /// <param name="length">The number of bytes to stream.</param>
    public UnknownLengthContent(long length)
    {
        _length = length;
    }

    /// <inheritdoc/>
    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        var chunk = new byte[ChunkSize];
        Array.Fill(chunk, (byte)'x');
        for (var written = 0L; written < _length; written += ChunkSize)
        {
            var count = (int)Math.Min(ChunkSize, _length - written);
            await stream.WriteAsync(chunk.AsMemory(0, count));
        }
    }

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
