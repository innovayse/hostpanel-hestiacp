using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>Reads the sizes and the counts HestiaCP reports.</summary>
public static class HestiaCpQuantity
{
    /// <summary>The number of bytes in the megabyte HestiaCP counts in (1024 times 1024).</summary>
    public const long BytesPerMegabyte = 1024L * 1024L;

    /// <summary>Converts a size in megabytes, as HestiaCP prints it, to bytes.</summary>
    /// <param name="megabytes">
    /// The printed size: a non-negative number. The word <c>unlimited</c>, nothing or anything
    /// else unreadable is no size.
    /// </param>
    /// <returns>The size in bytes, or <see langword="null"/> for an unlimited, missing or unreadable value.</returns>
    public static long? BytesFromMegabytes(string? megabytes)
    {
        var parsed = decimal.TryParse(
            megabytes,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var value);
        if (!parsed || value < 0)
        {
            return null;
        }

        // A size that does not fit in bytes of a 64 bit number is no size the panel could mean, not an overflow to
        // raise.
        if (value > long.MaxValue / BytesPerMegabyte)
        {
            return null;
        }

        return (long)(value * BytesPerMegabyte);
    }

    /// <summary>Reads a count, such as the number of domains or databases, as HestiaCP prints it.</summary>
    /// <param name="count">
    /// The printed count: a non-negative whole number. The word <c>unlimited</c>, nothing or anything else unreadable
    /// is no count.
    /// </param>
    /// <returns>The count, or <see langword="null"/> for an unlimited, missing or unreadable value.</returns>
    public static int? CountFrom(string? count)
    {
        var parsed = int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var value);
        return parsed ? value : null;
    }
}
