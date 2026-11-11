using Innovayse.Hostpanel.Plugins.HestiaCp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Domain;

/// <summary>The answer of a HestiaCP command that returns data.</summary>
/// <typeparam name="T">The kind of data the command returns.</typeparam>
/// <param name="Code">The return code; <see cref="HestiaCpReturnCode.Ok"/> when the command ran.</param>
/// <param name="Value">The data; <see langword="null"/> unless <paramref name="Code"/> is <see cref="HestiaCpReturnCode.Ok"/>, and also when the panel did not report the value.</param>
public sealed record HestiaCpReply<T>(HestiaCpReturnCode Code, T? Value)
    where T : class;
