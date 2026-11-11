using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>Rules for the text that is sent to the panel as a command argument or as the access key.</summary>
public static class HestiaCpArgument
{
    /// <summary>
    /// Tells whether a value can be sent to the panel: it is not empty and holds no control character.
    /// </summary>
    /// <param name="value">The value, which may be <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="false"/> for a missing or empty value and for one with a control character (a line break or a tab
    /// would split or change the command), which the panel would misread and the plugin therefore never sends.
    /// </returns>
    public static bool IsSendable([NotNullWhen(true)] string? value)
    {
        return !string.IsNullOrEmpty(value) && !value.Any(char.IsControl);
    }
}
