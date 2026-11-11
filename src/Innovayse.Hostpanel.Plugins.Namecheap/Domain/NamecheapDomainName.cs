namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// A fully qualified domain name split the way Namecheap addresses it: the first label and the remaining suffix.
/// </summary>
/// <param name="Label">The first label, for example <c>example</c> of <c>example.co.uk</c>.</param>
/// <param name="Tld">The rest after the first label, for example <c>co.uk</c>.</param>
public sealed record NamecheapDomainName(string Label, string Tld)
{
    /// <summary>Gets the whole name again.</summary>
    public string Full => Label + "." + Tld;

    /// <summary>Splits a domain name.</summary>
    /// <param name="domainName">The name as the host stores it.</param>
    /// <returns>
    /// The split name, or <see langword="null"/> when the text is not a name with at least two labels.
    /// </returns>
    public static NamecheapDomainName? TrySplit(string? domainName)
    {
        if (string.IsNullOrWhiteSpace(domainName))
        {
            return null;
        }

        var labels = domainName.Trim().TrimEnd('.').Split('.');
        if (labels.Length < 2 || labels.Any(string.IsNullOrWhiteSpace))
        {
            return null;
        }

        return new NamecheapDomainName(labels[0], string.Join('.', labels.Skip(1)));
    }
}
