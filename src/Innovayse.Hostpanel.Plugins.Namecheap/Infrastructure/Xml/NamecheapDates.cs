using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>
/// Reads the dates Namecheap answers with, for example <c>04/30/2021</c> or <c>4/30/2021 11:31:13 AM</c>. The one rule
/// for
/// it: the invariant culture, so the culture of the request (ru, hy) never decides how a date is read, and UTC for a
/// date
/// that names no offset, so the same text is the same moment on every host.
/// </summary>
internal static class NamecheapDates
{
    /// <summary>Reads a date.</summary>
    /// <param name="raw">The text Namecheap sent; may be absent or malformed.</param>
    /// <returns>The moment, or <see langword="null"/> when the text is absent or not a date.</returns>
    public static DateTimeOffset? Parse(string? raw)
    {
        return DateTimeOffset.TryParse(
            raw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? parsed
            : null;
    }
}
