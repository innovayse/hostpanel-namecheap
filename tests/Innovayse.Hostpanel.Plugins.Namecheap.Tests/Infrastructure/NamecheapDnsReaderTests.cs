using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How the answers about nameservers, host records and e-mail forwarding are read.</summary>
public sealed class NamecheapDnsReaderTests
{
    /// <summary>The command named in the exceptions.</summary>
    private const string Command = "namecheap.domains.dns.getHosts";

    /// <summary>Wraps result elements in the envelope element the readers receive.</summary>
    /// <param name="inner">The XML inside <c>CommandResponse</c>.</param>
    /// <returns>The <c>CommandResponse</c> element.</returns>
    private static XElement Response(string inner)
    {
        return XElement.Parse($"<CommandResponse>{inner}</CommandResponse>");
    }

    /// <summary>The nameservers are read in the order listed and an empty entry is left out.</summary>
    [Fact]
    public void ReadNameservers_ReadsTheNamesInOrder_AndSkipsEmptyEntries()
    {
        var response = Response(
            """
            <DomainDNSGetListResult><Nameserver>ns2.example.test</Nameserver><Nameserver> </Nameserver>
            <Nameserver>ns1.example.test</Nameserver></DomainDNSGetListResult>
            """);

        NamecheapDnsReader.ReadNameservers(response, Command).Should().Equal("ns2.example.test", "ns1.example.test");
    }

    /// <summary>An answer with no nameserver result is not read as an empty list.</summary>
    [Fact]
    public void ReadNameservers_WithoutAResult_Throws()
    {
        var act = () => NamecheapDnsReader.ReadNameservers(Response("<Other/>"), Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
        var absent = () => NamecheapDnsReader.ReadNameservers(null, Command);
        absent.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>The host records, their ids, their priority and the mail mode are read as Namecheap spells them.</summary>
    [Fact]
    public void ReadHosts_ReadsTheRecordsAndTheMailMode()
    {
        var response = Response(
            """
            <DomainDNSGetHostsResult IsUsingOurDNS="true" EmailType=" MX ">
              <host HostId="11" Name="@" Type="A" Address="192.0.2.1" TTL="1800" MXPref="10"/>
              <host HostId="12" Name="mail" Type="MX" Address="mx.example.test." TTL="3600" MXPref="5"/>
              <host Name="www" Type="CNAME" Address="example.test." TTL="60"/>
            </DomainDNSGetHostsResult>
            """);

        var zone = NamecheapDnsReader.ReadHosts(response, Command);

        zone.IsUsingOurDns.Should().BeTrue();
        zone.EmailType.Should().Be("MX");
        zone.Hosts.Should().Equal(
            new NamecheapDnsHost("11", "@", "A", "192.0.2.1", 1800, 10),
            new NamecheapDnsHost("12", "mail", "MX", "mx.example.test.", 3600, 5),
            new NamecheapDnsHost(null, "www", "CNAME", "example.test.", 60, null));
    }

    /// <summary>A zone with no mail mode and a foreign nameserver set reads as such.</summary>
    [Fact]
    public void ReadHosts_WithoutAMailMode_HasNone()
    {
        var response = Response(
            """<DomainDNSGetHostsResult IsUsingOurDNS="false" EmailType=""><host Name="@" Type="A" Address="a" TTL="60"/></DomainDNSGetHostsResult>""");

        var zone = NamecheapDnsReader.ReadHosts(response, Command);

        zone.IsUsingOurDns.Should().BeFalse();
        zone.EmailType.Should().BeNull();
    }

    /// <summary>
    /// A record with no readable time to live stops the read, because writing the zone back would change that record.
    /// </summary>
    /// <param name="ttl">The attribute text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("soon")]
    public void ReadHosts_WithAnUnreadableTtl_Throws(string ttl)
    {
        var response = Response(
            $"""<DomainDNSGetHostsResult><host Name="@" Type="A" Address="a" TTL="{ttl}"/></DomainDNSGetHostsResult>""");

        var act = () => NamecheapDnsReader.ReadHosts(response, Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>An answer with no host result throws.</summary>
    [Fact]
    public void ReadHosts_WithoutAResult_Throws()
    {
        var act = () => NamecheapDnsReader.ReadHosts(Response("<Other/>"), Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A forwarding rule is read from the mailbox and ForwardTo attributes; an incomplete rule is dropped.</summary>
    [Fact]
    public void ReadForwards_ReadsTheRules_AndDropsAnIncompleteOne()
    {
        var response = Response(
            """
            <DomainEmailForwardingResult Domain="example.test">
              <Forward mailbox=" info " ForwardTo=" a@example.test "/>
              <Forward mailbox="sales"/>
              <Forward ForwardTo="b@example.test"/>
            </DomainEmailForwardingResult>
            """);

        NamecheapDnsReader.ReadForwards(response, "namecheap.domains.dns.getEmailForwarding").Should().Equal(
            new NamecheapEmailForward("info", "a@example.test"));
    }

    /// <summary>An answer with no forwarding result throws.</summary>
    [Fact]
    public void ReadForwards_WithoutAResult_Throws()
    {
        var act = () => NamecheapDnsReader.ReadForwards(Response("<Other/>"), Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }
}
