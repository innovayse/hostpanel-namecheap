using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The DNS operations. Namecheap replaces the whole zone on every write, so the tests prove that a change keeps every
/// record it did not mean to touch, including the types the SDK has no value for, and that nothing is written when the
/// zone could not be read.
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

    /// <summary>A record is added to the zone without losing a record of a type the SDK does not know.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRecord_KeepsEveryOtherRecord_IncludingUnknownTypes()
    {
        var (harness, domain) = WithZone();
        var context = new RegistrarDnsRecordContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            NamecheapSamples.ARecord("api", "192.0.2.30"));

        var result = await harness.Plugin.AddDnsRecordAsync(context, CancellationToken.None);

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

        var added = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), mx),
            CancellationToken.None);
        var requestsAfterAdd = harness.Server.Requests.Count;
        var refused = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), noPriority),
            CancellationToken.None);

        added.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Hosts.Single(host => host.Type == "MX").MxPref.Should().Be(10);
        refused.Reason.Should().Be(RegistrarRefusalReason.DnsRecordInvalid);
        harness.Server.Requests.Should().HaveCount(requestsAfterAdd);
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

        var srvResult = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), srv),
            CancellationToken.None);
        var ttlResult = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), tooFast),
            CancellationToken.None);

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
                updated), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Hosts.Select(
            host => host.Address).Should().Equal("192.0.2.99", "v=spf1 -all", "0 issue \"ca.example.test\"");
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
                NamecheapSamples.ARecord()), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Hosts.Select(host => host.Type).Should().Equal("TXT", "CAA");
    }

    /// <summary>
    /// When the zone cannot be read, because the domain is not on Namecheap's nameservers, nothing is written.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_OnADomainWithCustomNameservers_IsRefused_AndNothingIsWritten()
    {
        var (harness, domain) = WithZone();
        domain.OurDns = false;

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.ARecord("api", "192.0.2.30")), CancellationToken.None);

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
            <DomainDNSGetHostsResult Domain="example.com"><Host HostId="1" Name="www" Type="A" Address="192.0.2.10" />
            </DomainDNSGetHostsResult></CommandResponse></ApiResponse>
            """;

        var act = () => harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.ARecord("api", "192.0.2.30")), CancellationToken.None);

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
