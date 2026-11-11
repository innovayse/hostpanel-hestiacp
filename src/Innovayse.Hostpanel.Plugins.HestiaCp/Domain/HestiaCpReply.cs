using System.Diagnostics.CodeAnalysis;
using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>
/// The answer of a HestiaCP command that returns data: either the data, or the return code that says why there is none.
/// Built only through <see cref="Success"/> and <see cref="Failure"/>, so a success always carries its value.
/// </summary>
/// <typeparam name="T">The kind of data the command returns.</typeparam>
public sealed class HestiaCpReply<T>
    where T : class
{
    /// <summary>The data of a success; <see langword="null"/> for a failure.</summary>
    private readonly T? _value;

    /// <summary>Initializes the reply.</summary>
    /// <param name="code">The return code.</param>
    /// <param name="value">The data, or <see langword="null"/> for a failure.</param>
    private HestiaCpReply(HestiaCpReturnCode code, T? value)
    {
        Code = code;
        _value = value;
    }

    /// <summary>
    /// Gets the return code; <see cref="HestiaCpReturnCode.Ok"/> when the command ran and returned its data.
    /// </summary>
    public HestiaCpReturnCode Code { get; }

    /// <summary>Builds the reply of a command that ran.</summary>
    /// <param name="value">The data.</param>
    /// <returns>The reply, with <see cref="HestiaCpReturnCode.Ok"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public static HestiaCpReply<T> Success(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new HestiaCpReply<T>(HestiaCpReturnCode.Ok, value);
    }

    /// <summary>Builds the reply of a command that failed.</summary>
    /// <param name="code">The return code that says why; never <see cref="HestiaCpReturnCode.Ok"/>.</param>
    /// <returns>The reply, without data.</returns>
    /// <exception cref="ArgumentException"><paramref name="code"/> is <see cref="HestiaCpReturnCode.Ok"/>.</exception>
    public static HestiaCpReply<T> Failure(HestiaCpReturnCode code)
    {
        return code == HestiaCpReturnCode.Ok
            ? throw new ArgumentException("A failure cannot carry the code of a success.", nameof(code))
            : new HestiaCpReply<T>(code, null);
    }

    /// <summary>Reads the data of a success.</summary>
    /// <param name="value">The data when the command ran.</param>
    /// <returns>
    /// <see langword="true"/> when the command ran and <paramref name="value"/> is set; <see langword="false"/> for a
    /// failure, whose reason is <see cref="Code"/>.
    /// </returns>
    public bool TryGet([NotNullWhen(true)] out T? value)
    {
        value = _value;
        return value is not null;
    }
}
