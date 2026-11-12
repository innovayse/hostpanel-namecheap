using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>
/// Reads the dates Namecheap answers with, for example <c>04/30/2021</c> or <c>4/30/2021 11:31:13 AM</c>. The one rule
/// for it: the invariant culture, so the culture of the request (ru, hy) never decides how a date is read, and UTC for
/// a date that names no offset, so the same text is the same moment on every host. The renewal answer has a time, and
/// some servers put a narrow no-break space before <c>AM</c> or <c>PM</c> where others put a plain space.
/// </summary>
internal static class NamecheapDates
{
    /// <summary>The narrow no-break space a server may put before the AM or PM designator.</summary>
    private const char NarrowNoBreakSpace = '\u202F';

    /// <summary>The no-break space a server may put where a plain space belongs.</summary>
    private const char NoBreakSpace = '\u00A0';

    /// <summary>Reads a date.</summary>
    /// <param name="raw">The text Namecheap sent; may be absent or malformed.</param>
    /// <returns>The moment, or <see langword="null"/> when the text is absent or not a date.</returns>
    public static DateTimeOffset? Parse(string? raw)
    {
        var text = raw?.Replace(NarrowNoBreakSpace, ' ').Replace(NoBreakSpace, ' ');
        return DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? parsed
            : null;
    }
}
