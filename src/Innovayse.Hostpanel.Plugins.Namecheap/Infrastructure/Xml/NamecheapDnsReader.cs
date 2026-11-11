using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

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

    /// <summary>The element of one host record.</summary>
    private const string HostEntry = "Host";

    /// <summary>The element of the e-mail forwarding answer.</summary>
    private const string ForwardingResult = "DomainDNSGetEmailForwardingResult";

    /// <summary>The element of one forwarding rule.</summary>
    private const string ForwardEntry = "Forward";

    /// <summary>Reads the nameservers of a domain.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The nameservers and whether they are Namecheap's own.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no nameserver result.</exception>
    public static NamecheapNameserverState ReadNameservers(XElement? response, string command)
    {
        var result = response.Child(NameserverResult) ?? throw new NamecheapUnexpectedReplyException(command);
        var servers = result.Children(NameserverEntry)
            .Select(entry => entry.Text())
            .Where(text => text.Length > 0)
            .ToList();

        return new NamecheapNameserverState(NamecheapXml.IsTrue(result.Attr("IsUsingOurDNS")), servers);
    }

    /// <summary>Reads the host records of a zone.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The records, with the type spelled as Namecheap spells it.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer holds no result, or a record has no readable time to live: the record would be written back wrongly.
    /// </exception>
    public static IReadOnlyList<NamecheapDnsHost> ReadHosts(XElement? response, string command)
    {
        var result = response.Child(HostsResult) ?? throw new NamecheapUnexpectedReplyException(command);
        return result.Children(HostEntry)
            .Select(entry => new NamecheapDnsHost(
                entry.Attr("HostId"),
                entry.Attr("Name") ?? string.Empty,
                entry.Attr("Type") ?? string.Empty,
                entry.Attr("Address") ?? string.Empty,
                NamecheapXml.ToInt(entry.Attr("TTL")) ?? throw new NamecheapUnexpectedReplyException(command),
                NamecheapXml.ToInt(entry.Attr("MXPref"))))
            .ToList();
    }

    /// <summary>Reads the e-mail forwarding rules of a domain.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>
    /// The rules; the text of a rule is its destination and its <c>mailbox</c> attribute the local part.
    /// </returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no result.</exception>
    public static IReadOnlyList<NamecheapEmailForward> ReadForwards(XElement? response, string command)
    {
        var result = response.Child(ForwardingResult) ?? throw new NamecheapUnexpectedReplyException(command);
        return result.Children(ForwardEntry)
            .Select(entry => new NamecheapEmailForward(entry.Attr("mailbox")?.Trim() ?? string.Empty, entry.Text()))
            .Where(rule => rule.Mailbox.Length > 0 && rule.ForwardTo.Length > 0)
            .ToList();
    }
}
