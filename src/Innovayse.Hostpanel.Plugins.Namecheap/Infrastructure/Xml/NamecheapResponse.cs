using System.Xml.Linq;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>A Namecheap answer after its envelope was read.</summary>
/// <param name="ErrorNumber">
/// The number of the first error when Namecheap answered <c>ERROR</c>, otherwise <see langword="null"/>.
/// </param>
/// <param name="CommandResponse">
/// The <c>CommandResponse</c> element of an answer that said <c>OK</c>; <see langword="null"/> for an error or an
/// answer without one.
/// </param>
internal sealed record NamecheapResponse(string? ErrorNumber, XElement? CommandResponse)
{
    /// <summary>Gets a value indicating whether Namecheap refused the command.</summary>
    public bool IsError => ErrorNumber is not null;
}
