using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>Reads the answer to the read of a child nameserver.</summary>
internal static class NamecheapNameserverReader
{
    /// <summary>
    /// Reads a child nameserver. The address is taken from the <c>IP</c> attribute of the result or from <c>IP</c>
    /// elements below it, because the published example is the only source for the shape (verify against the vendor
    /// docs).
    /// </summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="hostName">The name that was asked for.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The nameserver.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer has no result for the nameserver.</exception>
    public static NamecheapChildNameserver ReadInfo(XElement? response, string hostName, string command)
    {
        var result = response.Child(NamecheapResults.NsInfo) ?? throw new NamecheapUnexpectedReplyException(command);
        var addresses = new List<string>();
        if (result.Attr(NamecheapAttributes.Ip) is { Length: > 0 } attribute)
        {
            addresses.Add(attribute.Trim());
        }

        addresses.AddRange(
            result.Descendants()
                .Where(element => string.Equals(
                    element.Name.LocalName,
                    NamecheapAttributes.Ip,
                    StringComparison.OrdinalIgnoreCase))
                .Select(element => element.Value.Trim())
                .Where(text => text.Length > 0));
        return new NamecheapChildNameserver(hostName, addresses);
    }
}
