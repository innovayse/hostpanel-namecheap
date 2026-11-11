namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// A fully qualified domain name split the way Namecheap addresses it: the first label and the remaining suffix.
/// </summary>
/// <param name="Label">The first label, for example <c>example</c> of <c>example.co.uk</c>.</param>
/// <param name="Tld">The rest after the first label, for example <c>co.uk</c>.</param>
public sealed record NamecheapDomainName(string Label, string Tld)
{
    /// <summary>The character that separates the labels of a name.</summary>
    private const char LabelSeparator = '.';

    /// <summary>The character a label may hold besides letters and digits.</summary>
    private const char Hyphen = '-';

    /// <summary>The most characters a label may have.</summary>
    private const int MaxLabelLength = 63;

    /// <summary>Gets the whole name again.</summary>
    public string Full => Label + LabelSeparator + Tld;

    /// <summary>Splits a domain name.</summary>
    /// <param name="domainName">The name as the host stores it.</param>
    /// <returns>
    /// The split name, or <see langword="null"/> when the text is not a name with at least two labels, or a label holds
    /// a character a name cannot have. A comma, for one, would put several names into a list that Namecheap takes comma
    /// separated.
    /// </returns>
    public static NamecheapDomainName? TrySplit(string? domainName)
    {
        if (string.IsNullOrWhiteSpace(domainName))
        {
            return null;
        }

        var labels = domainName.Trim().TrimEnd(LabelSeparator).Split(LabelSeparator);
        if (labels.Length < 2 || !labels.All(IsLabel))
        {
            return null;
        }

        return new NamecheapDomainName(labels[0], string.Join(LabelSeparator, labels.Skip(1)));
    }

    /// <summary>Tells whether a text can be one label of a domain name.</summary>
    /// <param name="label">The text between two dots.</param>
    /// <returns>
    /// <see langword="true"/> for one to 63 letters, digits or hyphens; international names count, white space and
    /// separators do not.
    /// </returns>
    private static bool IsLabel(string label)
    {
        return label.Length is > 0 and <= MaxLabelLength
            && label.All(character => char.IsLetterOrDigit(character) || character == Hyphen);
    }
}
