using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>Checks that a web domain is a well formed host name before it is sent to the panel.</summary>
public static class HestiaCpDomainName
{
    /// <summary>The longest domain name DNS allows.</summary>
    private const int MaxLength = 253;

    /// <summary>The longest label DNS allows.</summary>
    private const int MaxLabelLength = 63;

    /// <summary>
    /// Tells whether a value is a domain name the panel can hold: at least two labels of ASCII
    /// letters, digits and hyphens.
    /// </summary>
    /// <param name="value">The domain, which may be <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when every label is 1 to 63 characters and neither starts nor ends with a hyphen.
    /// </returns>
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        if (!HestiaCpArgument.IsSendable(value) || value.Length > MaxLength)
        {
            return false;
        }

        var labels = value.Split('.');
        return labels.Length >= 2 && labels.All(IsLabel);
    }

    /// <summary>Tells whether a value is one label of a domain name.</summary>
    /// <param name="label">The label.</param>
    /// <returns>
    /// <see langword="true"/> for a label of allowed length made of ASCII letters, digits and inner hyphens.
    /// </returns>
    private static bool IsLabel(string label)
    {
        return label.Length is >= 1 and <= MaxLabelLength
            && label[0] != '-'
            && label[^1] != '-'
            && label.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');
    }
}
