using System.Text;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Tests.Support;

/// <summary>
/// Reads the pixel size of a WebP image from its header, the only part of the format the listing tests need.
/// </summary>
internal static class WebpHeader
{
    /// <summary>The offset of the <c>RIFF</c> tag, which opens the file.</summary>
    private const int RiffOffset = 0;

    /// <summary>The length of the four letter names of the container and its chunks.</summary>
    private const int NameLength = 4;

    /// <summary>The number of bits in a byte.</summary>
    private const int ByteBits = 8;

    /// <summary>
    /// The value stored for a size is one less than the size: a lossless or extended image has no width of zero.
    /// </summary>
    private const int StoredSizeBias = 1;

    /// <summary>The offset of the <c>WEBP</c> tag in the RIFF container.</summary>
    private const int FormatOffset = 8;

    /// <summary>The offset of the four letter name of the first chunk.</summary>
    private const int ChunkNameOffset = 12;

    /// <summary>
    /// The offset of the width of a lossy image (<c>VP8 </c>): 14 bits, after the frame tag and the start code.
    /// </summary>
    private const int LossyWidthOffset = 26;

    /// <summary>The offset of the height of a lossy image.</summary>
    private const int LossyHeightOffset = 28;

    /// <summary>
    /// The offset of the packed width and height of a lossless image (<c>VP8L</c>), after its signature byte.
    /// </summary>
    private const int LosslessSizeOffset = 21;

    /// <summary>The offset of the 24 bit width minus one of an extended image (<c>VP8X</c>).</summary>
    private const int ExtendedWidthOffset = 24;

    /// <summary>The offset of the 24 bit height minus one of an extended image.</summary>
    private const int ExtendedHeightOffset = 27;

    /// <summary>The shortest file that holds every field read here.</summary>
    private const int MinimumLength = 30;

    /// <summary>The mask of a 14 bit size field.</summary>
    private const int FourteenBits = 0x3FFF;

    /// <summary>The number of bits of a lossless width.</summary>
    private const int LosslessWidthBits = 14;

    /// <summary>Reads the pixel size of a WebP image.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy,
    /// lossless or extended WebP image.
    /// </returns>
    public static (int Width, int Height)? ReadSize(byte[] bytes)
    {
        if (bytes.Length < MinimumLength || Name(bytes, RiffOffset) != "RIFF" || Name(bytes, FormatOffset) != "WEBP")
        {
            return null;
        }

        switch (Name(bytes, ChunkNameOffset))
        {
            case "VP8 ":
                return (
                    BitConverter.ToUInt16(bytes, LossyWidthOffset) & FourteenBits,
                    BitConverter.ToUInt16(bytes, LossyHeightOffset) & FourteenBits);
            case "VP8L":
                var bits = BitConverter.ToUInt32(bytes, LosslessSizeOffset);
                var width = (int)(bits & FourteenBits) + StoredSizeBias;
                var height = (int)((bits >> LosslessWidthBits) & FourteenBits) + StoredSizeBias;
                return (width, height);
            case "VP8X":
                return (
                    ThreeBytes(bytes, ExtendedWidthOffset) + StoredSizeBias,
                    ThreeBytes(bytes, ExtendedHeightOffset) + StoredSizeBias);
            default:
                return null;
        }
    }

    /// <summary>Reads a four letter name.</summary>
    /// <param name="bytes">The file content.</param>
    /// <param name="offset">Where the name starts.</param>
    /// <returns>The four ASCII letters.</returns>
    private static string Name(byte[] bytes, int offset)
    {
        return Encoding.ASCII.GetString(bytes, offset, NameLength);
    }

    /// <summary>Reads a 24 bit little endian number.</summary>
    /// <param name="bytes">The file content.</param>
    /// <param name="offset">Where the number starts.</param>
    /// <returns>The number.</returns>
    private static int ThreeBytes(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << ByteBits) | (bytes[offset + 2] << (2 * ByteBits));
    }
}
