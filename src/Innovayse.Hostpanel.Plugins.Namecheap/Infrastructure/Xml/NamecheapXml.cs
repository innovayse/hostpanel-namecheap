using System.Globalization;
using System.Xml.Linq;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>
/// Small readers for Namecheap's XML. Namecheap declares a default namespace on the envelope and spells some names with
/// a different case in its documentation and in its answers (a host record is the element <c>host</c> in an answer), so
/// every name is matched by its local name and ignoring case.
/// </summary>
internal static class NamecheapXml
{
    /// <summary>The text Namecheap uses for a true flag.</summary>
    private const string TrueText = "true";

    /// <summary>Finds the first child element with a name.</summary>
    /// <param name="parent">The parent, or <see langword="null"/>.</param>
    /// <param name="name">The local name.</param>
    /// <returns>The child, or <see langword="null"/> when there is none or the parent is absent.</returns>
    public static XElement? Child(this XElement? parent, string name)
    {
        return parent?.Elements().FirstOrDefault(element => Is(element, name));
    }

    /// <summary>Finds every child element with a name.</summary>
    /// <param name="parent">The parent, or <see langword="null"/>.</param>
    /// <param name="name">The local name.</param>
    /// <returns>The children; none when the parent is absent.</returns>
    public static IEnumerable<XElement> Children(this XElement? parent, string name)
    {
        if (parent is null)
        {
            return Enumerable.Empty<XElement>();
        }

        return parent.Elements().Where(element => Is(element, name));
    }

    /// <summary>Reads an attribute by its local name, ignoring case.</summary>
    /// <param name="element">The element, or <see langword="null"/>.</param>
    /// <param name="name">The attribute name.</param>
    /// <returns>The value, or <see langword="null"/> when the attribute or the element is absent.</returns>
    public static string? Attr(this XElement? element, string name)
    {
        return element?.Attributes()
            .FirstOrDefault(
                attribute => string.Equals(attribute.Name.LocalName, name, StringComparison.OrdinalIgnoreCase))
            ?.Value;
    }

    /// <summary>Reads the trimmed text of an element.</summary>
    /// <param name="element">The element, or <see langword="null"/>.</param>
    /// <returns>The text; empty when the element is absent.</returns>
    public static string Text(this XElement? element)
    {
        return element?.Value.Trim() ?? string.Empty;
    }

    /// <summary>Tells whether a flag attribute says true.</summary>
    /// <param name="value">The attribute value.</param>
    /// <returns><see langword="true"/> for <c>true</c>, ignoring case.</returns>
    public static bool IsTrue(string? value)
    {
        return string.Equals(value?.Trim(), TrueText, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads a whole number the invariant way.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The number, or <see langword="null"/> when the text is absent or not a whole number.</returns>
    public static int? ToInt(string? value)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    /// <summary>Tells whether an element has a name.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The local name.</param>
    /// <returns><see langword="true"/> when the names are equal, ignoring case.</returns>
    private static bool Is(XElement element, string name)
    {
        return string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase);
    }
}
