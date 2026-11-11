using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The DNS operations. Namecheap replaces the whole zone on every write, so the tests prove that a change keeps every
/// record it did not mean to touch, including the types the SDK has no value for, that a mail exchanger record is never
/// dropped for want of the mail mode, and that nothing is written when the zone could not be read.
/// </summary>
public sealed class NamecheapDnsTests
{
    /// <summary>Builds a harness whose domain holds an address record, a text record and a CAA record.</summary>
    /// <returns>The harness and the domain.</returns>
    private static (NamecheapHarness Harness, FakeDomain Domain) WithZone()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.Hosts.Add(new NamecheapDnsHost("1", "www", "A", "192.0.2.10", 300, null));
        domain.Hosts.Add(new NamecheapDnsHost("2", "@", "TXT", "v=spf1 -all", 1800, null));
        domain.Hosts.Add(new NamecheapDnsHost("3", "@", "CAA", "0 issue \"ca.example.test\"", 1800, null));
        return (harness, domain);
    }

    /// <summary>Builds the context that adds a record to the sample domain.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The context.</returns>
    private static RegistrarDnsRecordContext Adding(RegistrarDnsRecord record)
    {
        return new RegistrarDnsRecordContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), record);
    }

    /// <summary>
    /// The records the SDK can describe are listed with their ids; a type it has no value for is left out.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRecords_ListsTheTypesTheSdkKnows()
    {
        var (harness, _) = WithZone();

        var result = await harness.Plugin.GetDnsRecordsAsync(NamecheapSamples.DomainContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.Select(record => (record.Id, record.Type, record.Host, record.Value, record.Ttl)).Should().Equal(
            ("1", RegistrarDnsRecordType.A, "www", "192.0.2.10", 300),
            ("2", RegistrarDnsRecordType.Txt, "@", "v=spf1 -all", 1800));
    }

    /// <summary>
    /// The zone of a domain on other nameservers is not Namecheap's to edit: reading it is refused, and the flag
    /// Namecheap sets in its answer decides that, not an error number.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRecords_OfADomainWithCustomNameservers_IsRefused()
    {
        var (harness, domain) = WithZone();
        domain.OurDns = false;

        var result = await harness.Plugin.GetDnsRecordsAsync(NamecheapSamples.DomainContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
    }

    /// <summary>A record is added to the zone without losing a record of a type the SDK does not know.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRecord_KeepsEveryOtherRecord_IncludingUnknownTypes()
    {
        var (harness, domain) = WithZone();

        var result = await harness.Plugin.AddDnsRecordAsync(
            Adding(NamecheapSamples.ARecord("api", "192.0.2.30")),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Hosts.Select(host => (host.Name, host.Type, host.Address)).Should().Equal(
            ("www", "A", "192.0.2.10"),
            ("@", "TXT", "v=spf1 -all"),
            ("@", "CAA", "0 issue \"ca.example.test\""),
            ("api", "A", "192.0.2.30"));
    }

    /// <summary>
    /// An MX record is written with its priority, and one without a priority is refused before anything is read.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRecord_WritesTheMxPriority_AndRefusesAnMxWithoutOne()
    {
        var (harness, domain) = WithZone();
        var mx = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 300, 10);
        var noPriority = mx with { Priority = null };

        var added = await harness.Plugin.AddDnsRecordAsync(Adding(mx), CancellationToken.None);
        var requestsAfterAdd = harness.Server.Requests.Count;
        var refused = await harness.Plugin.AddDnsRecordAsync(Adding(noPriority), CancellationToken.None);

        added.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Hosts.Single(host => host.Type == "MX").MxPref.Should().Be(10);
        refused.Reason.Should().Be(RegistrarRefusalReason.DnsRecordInvalid);
        harness.Server.Requests.Should().HaveCount(requestsAfterAdd);
    }

    /// <summary>
    /// Namecheap drops a mail exchanger record without an error unless the mode of the zone is <c>MX</c>, so the write
    /// that adds one carries that mode and the record is kept, whatever mode the zone was in.
    /// </summary>
    /// <param name="mode">The mail mode the zone was in.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("NONE")]
    [InlineData("FWD")]
    [InlineData("MX")]
    public async Task AddRecord_OfAnMxRecord_SendsTheMxMode_SoTheRecordIsNotDropped(string mode)
    {
        var (harness, domain) = WithZone();
        domain.EmailType = mode;
        var mx = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 300, 10);

        var result = await harness.Plugin.AddDnsRecordAsync(Adding(mx), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.DnsSetHosts)
            .Form[NamecheapFields.EmailType].Should().Be("MX");
        domain.EmailType.Should().Be("MX");
        domain.Hosts.Select(host => host.Type).Should().Equal("A", "TXT", "CAA", "MX");
    }

    /// <summary>
    /// A write that adds no mail exchanger record carries the mode the zone was read in, so a zone set to a mail
    /// service stays on it, and a mail exchanger record the zone holds stays too.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRecord_OfAnotherType_KeepsTheMailModeOfTheZone()
    {
        var (harness, domain) = WithZone();
        domain.EmailType = "MX";
        domain.Hosts.Add(new NamecheapDnsHost("4", "@", "MX", "mail.example.test", 300, 10));

        var result = await harness.Plugin.AddDnsRecordAsync(
            Adding(NamecheapSamples.ARecord("api", "192.0.2.30")),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.DnsSetHosts)
            .Form[NamecheapFields.EmailType].Should().Be("MX");
        domain.Hosts.Should().Contain(host => host.Type == "MX" && host.MxPref == 10);
    }

    /// <summary>
    /// A zone on a mail service keeps that mode when an address record is added: only an MX record moves it to the mode
    /// that keeps MX records.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRecord_OfAnAddressRecord_DoesNotMoveAZoneOffItsMailService()
    {
        var (harness, domain) = WithZone();
        domain.EmailType = "GMAIL";

        await harness.Plugin.AddDnsRecordAsync(
            Adding(NamecheapSamples.ARecord("api", "192.0.2.30")),
            CancellationToken.None);

        domain.EmailType.Should().Be("GMAIL");
        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.DnsSetHosts)
            .Form[NamecheapFields.EmailType].Should().Be("GMAIL");
    }

    /// <summary>Deleting a record in a zone on the MX mode keeps the mode and the mail exchanger record.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteRecord_InAZoneOnTheMxMode_KeepsTheMxRecord()
    {
        var (harness, domain) = WithZone();
        domain.EmailType = "MX";
        domain.Hosts.Add(new NamecheapDnsHost("4", "@", "MX", "mail.example.test", 300, 10));

        var result = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.ARecord()),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.EmailType.Should().Be("MX");
        domain.Hosts.Select(host => host.Type).Should().Equal("TXT", "CAA", "MX");
    }

    /// <summary>
    /// A record Namecheap cannot hold is refused: a type it has no record for, or a time to live outside its range.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRecord_Namecheap_CannotHold_IsRefused()
    {
        var (harness, _) = WithZone();
        var srv = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Srv, "_sip._tcp", "sip.example.test", 300, 10);
        var tooFast = NamecheapSamples.ARecord() with { Ttl = 10 };

        var srvResult = await harness.Plugin.AddDnsRecordAsync(Adding(srv), CancellationToken.None);
        var ttlResult = await harness.Plugin.AddDnsRecordAsync(Adding(tooFast), CancellationToken.None);

        srvResult.Reason.Should().Be(RegistrarRefusalReason.DnsRecordInvalid);
        ttlResult.Reason.Should().Be(RegistrarRefusalReason.DnsRecordInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A record is found by its id when the host gives one, and replaced in place.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdateRecord_FindsTheRecordById_AndKeepsTheOthers()
    {
        var (harness, domain) = WithZone();
        var current = NamecheapSamples.ARecord("stale-name", "198.51.100.1") with { Id = "1" };
        var updated = NamecheapSamples.ARecord("www", "192.0.2.99");

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                current,
                updated),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Hosts.Select(host => host.Address)
            .Should().Equal("192.0.2.99", "v=spf1 -all", "0 issue \"ca.example.test\"");
    }

    /// <summary>A record that is not there and was not already changed is not found, and nothing is written.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdateRecord_OfAMissingRecord_IsNotFound_AndNothingIsWritten()
    {
        var (harness, _) = WithZone();
        var missing = NamecheapSamples.ARecord("nothing", "198.51.100.1");

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                missing,
                NamecheapSamples.ARecord("nothing", "198.51.100.2")),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.CountOf(NamecheapCommands.DnsSetHosts).Should().Be(0);
    }

    /// <summary>Deleting a record removes only that record.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteRecord_RemovesOnlyThatRecord()
    {
        var (harness, domain) = WithZone();

        var result = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.ARecord()),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Hosts.Select(host => host.Type).Should().Equal("TXT", "CAA");
    }

    /// <summary>
    /// When the zone cannot be edited, because the domain is not on Namecheap's nameservers, nothing is written.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_OnADomainWithCustomNameservers_IsRefused_AndNothingIsWritten()
    {
        var (harness, domain) = WithZone();
        domain.OurDns = false;

        var result = await harness.Plugin.AddDnsRecordAsync(
            Adding(NamecheapSamples.ARecord("api", "192.0.2.30")),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.CountOf(NamecheapCommands.DnsSetHosts).Should().Be(0);
    }

    /// <summary>
    /// A zone that cannot be read as written is an unknown state, so the call throws instead of writing it back
    /// wrongly.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_WhenARecordHasNoTimeToLive_Throws_AndNothingIsWritten()
    {
        var (harness, _) = WithZone();
        harness.Server.RawReply = """
            <?xml version="1.0"?><ApiResponse Status="OK"><CommandResponse>
            <DomainDNSGetHostsResult Domain="example.com" IsUsingOurDNS="true">
            <host HostId="1" Name="www" Type="A" Address="192.0.2.10" />
            </DomainDNSGetHostsResult></CommandResponse></ApiResponse>
            """;

        var act = () => harness.Plugin.AddDnsRecordAsync(
            Adding(NamecheapSamples.ARecord("api", "192.0.2.30")),
            CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
        harness.Server.CountOf(NamecheapCommands.DnsSetHosts).Should().Be(0);
    }

    /// <summary>Switching DNS management on delegates a domain on custom nameservers to Namecheap's own.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DnsManagement_SwitchedOn_DelegatesTheDomain()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.OurDns = false;

        var result = await harness.Plugin.SetDnsManagementAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.OurDns.Should().BeTrue();
    }

    /// <summary>
    /// Namecheap has no call that switches hosting off: a domain on its nameservers answers not supported, one that is
    /// not is already off.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DnsManagement_SwitchedOff_IsNotSupported_OrAlreadyApplied()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain("hosted.com");
        harness.Server.AddDomain("custom.com").OurDns = false;

        var hosted = await harness.Plugin.SetDnsManagementAsync(
            NamecheapSamples.Flag(false, "hosted.com"),
            CancellationToken.None);
        var custom = await harness.Plugin.SetDnsManagementAsync(
            NamecheapSamples.Flag(false, "custom.com"),
            CancellationToken.None);

        hosted.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        custom.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.DnsSetDefault).Should().Be(0);
    }
}
