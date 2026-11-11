using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>What Namecheap answered to a command that answers a value: the value, or a refusal.</summary>
/// <typeparam name="T">The value the command answers.</typeparam>
/// <param name="Failure">Why Namecheap refused, or <see langword="null"/> when it answered.</param>
/// <param name="Value">
/// The value. It is <see langword="null"/> after a refusal, and after an answer that says the thing asked for is not
/// there (a domain the account does not list).
/// </param>
public sealed record NamecheapReply<T>(NamecheapFailure? Failure, T? Value)
    where T : class
{
    /// <summary>Gets a value indicating whether Namecheap answered.</summary>
    public bool IsAccepted => Failure is null;

    /// <summary>Builds the reply of a command Namecheap answered.</summary>
    /// <param name="value">The value, or <see langword="null"/> when the thing asked for is not there.</param>
    /// <returns>The reply.</returns>
    public static NamecheapReply<T> Answered(T? value)
    {
        return new NamecheapReply<T>(null, value);
    }

    /// <summary>Builds the reply of a command Namecheap refused.</summary>
    /// <param name="failure">Why it refused.</param>
    /// <returns>The reply.</returns>
    public static NamecheapReply<T> Refused(NamecheapFailure failure)
    {
        return new NamecheapReply<T>(failure, null);
    }

    /// <summary>Gets the value of an answer that must have one.</summary>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">
    /// The reply is a refusal or carries no value, which the client never produces for such a command.
    /// </exception>
    public T Require()
    {
        return Value ?? throw new InvalidOperationException("The reply of Namecheap has no value.");
    }
}
