namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>One e-mail forwarding rule as Namecheap stores it.</summary>
/// <param name="Mailbox">The local part of the address on the domain that is forwarded.</param>
/// <param name="ForwardTo">The address mail is forwarded to.</param>
public sealed record NamecheapEmailForward(string Mailbox, string ForwardTo)
{
    /// <summary>The character that separates the local part from the domain in an address.</summary>
    private const char AddressSeparator = '@';

    /// <summary>
    /// Reads the mailbox out of the source of a rule. The host stores the source as a mailbox name or as a whole
    /// address,
    /// and Namecheap keeps only the local part.
    /// </summary>
    /// <param name="source">The source as the host stores it.</param>
    /// <returns>The local part.</returns>
    public static string MailboxOf(string source)
    {
        var trimmed = source.Trim();
        var at = trimmed.IndexOf(AddressSeparator);
        return at < 0 ? trimmed : trimmed[..at];
    }

    /// <summary>Tells whether this rule belongs to a source.</summary>
    /// <param name="source">The source as the host stores it.</param>
    /// <returns><see langword="true"/> when the mailbox is the one the source names.</returns>
    public bool IsFor(string source)
    {
        return string.Equals(Mailbox, MailboxOf(source), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells whether this rule sends mail to a destination.</summary>
    /// <param name="destination">The destination address.</param>
    /// <returns><see langword="true"/> when the destination is the same, ignoring case.</returns>
    public bool SendsTo(string destination)
    {
        return string.Equals(ForwardTo, destination.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
