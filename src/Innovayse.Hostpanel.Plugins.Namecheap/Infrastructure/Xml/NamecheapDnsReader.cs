using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>Reads the answers about nameservers, host records and e-mail forwarding.</summary>
internal static class NamecheapDnsReader
{
    /// <summary>The element of the nameserver answer.</summary>
    private const string NameserverResult = "DomainDNSGetListResult";

    /// <summary>The element of one nameserver.</summary>
    private const string NameserverEntry = "Nameserver";

    /// <summary>The element of the host record answer.</summary>
    private const string HostsResult = "DomainDNSGetHostsResult";

    /// <summary>The element of one host record; Namecheap sends it in lower case.</summary>
    private const string HostEntry = "host";

    /// <summary>
    /// The element of the e-mail forwarding answer. The same element holds the answer to a change of the rules.
    /// </summary>
    private const string ForwardingResult = "DomainEmailForwardingResult";

    /// <summary>The element of one forwarding rule.</summary>
    private const string ForwardEntry = "Forward";

    /// <summary>Reads the nameservers of a domain.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The nameservers, in the order Namecheap lists them.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no nameserver result.</exception>
    public static IReadOnlyList<string> ReadNameservers(XElement? response, string command)
    {
        var result = response.Child(NameserverResult) ?? throw new NamecheapUnexpectedReplyException(command);
        return result.Children(NameserverEntry)
            .Select(entry => entry.Text())
            .Where(text => text.Length > 0)
            .ToList();
    }

    /// <summary>Reads the host records of a zone with its mail mode.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The zone, with the record types spelled as Namecheap spells them.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer holds no result, or a record has no readable time to live: the record would be written back wrongly.
    /// </exception>
    public static NamecheapDnsZone ReadHosts(XElement? response, string command)
    {
        var result = response.Child(HostsResult) ?? throw new NamecheapUnexpectedReplyException(command);
        var hosts = result.Children(HostEntry)
            .Select(entry => new NamecheapDnsHost(
                entry.Attr(NamecheapAttributes.HostId),
                entry.Attr(NamecheapAttributes.Name) ?? string.Empty,
                entry.Attr(NamecheapAttributes.Type) ?? string.Empty,
                entry.Attr(NamecheapAttributes.Address) ?? string.Empty,
                NamecheapXml.ToInt(entry.Attr(NamecheapAttributes.Ttl))
                    ?? throw new NamecheapUnexpectedReplyException(command),
                NamecheapXml.ToInt(entry.Attr(NamecheapAttributes.MxPref))))
            .ToList();
        var mode = result.Attr(NamecheapFields.EmailType)?.Trim();

        return new NamecheapDnsZone(
            NamecheapXml.IsTrue(result.Attr(NamecheapAttributes.IsUsingOurDns)),
            string.IsNullOrEmpty(mode) ? null : mode,
            hosts);
    }

    /// <summary>Reads the e-mail forwarding rules of a domain.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>
    /// The rules; the <c>mailbox</c> attribute of a rule is the local part and its <c>ForwardTo</c> attribute the
    /// destination.
    /// </returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no result.</exception>
    public static IReadOnlyList<NamecheapEmailForward> ReadForwards(XElement? response, string command)
    {
        var result = response.Child(ForwardingResult) ?? throw new NamecheapUnexpectedReplyException(command);
        return result.Children(ForwardEntry)
            .Select(entry => new NamecheapEmailForward(
                entry.Attr(NamecheapAttributes.Mailbox)?.Trim() ?? string.Empty,
                entry.Attr(NamecheapAttributes.ForwardTo)?.Trim() ?? string.Empty))
            .Where(rule => rule.Mailbox.Length > 0 && rule.ForwardTo.Length > 0)
            .ToList();
    }
}
