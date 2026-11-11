using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// What Namecheap answered to a command that changes something and answers nothing else: it did it, or it refused. An
/// exception, not a reply, means the outcome is not known.
/// </summary>
/// <param name="Failure">Why Namecheap refused, or <see langword="null"/> when it did the work.</param>
public sealed record NamecheapReply(NamecheapFailure? Failure)
{
    /// <summary>Gets the reply of a command Namecheap carried out.</summary>
    public static NamecheapReply Accepted { get; } = new((NamecheapFailure?)null);

    /// <summary>Gets a value indicating whether Namecheap did the work.</summary>
    public bool IsAccepted => Failure is null;

    /// <summary>Builds the reply of a command Namecheap refused.</summary>
    /// <param name="failure">Why it refused.</param>
    /// <returns>The reply.</returns>
    public static NamecheapReply Refused(NamecheapFailure failure)
    {
        return new NamecheapReply(failure);
    }
}
