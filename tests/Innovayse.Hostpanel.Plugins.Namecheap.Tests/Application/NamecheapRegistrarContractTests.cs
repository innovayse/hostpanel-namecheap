using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The promises of <see cref="IRegistrarOperationsPlugin"/> and its optional interfaces that the compiler cannot see,
/// checked with the SDK's own <see cref="RegistrarContract"/> against a fake Namecheap account that behaves as the real
/// one does: it keeps the state, so a repeat of a purchase would buy again unless the plugin recognises the earlier
/// work.
/// </summary>
public sealed class NamecheapRegistrarContractTests
{
    /// <summary>The expiry the host holds for the domain before a renewal.</summary>
    private static readonly DateTimeOffset HeldExpiry = new(FakeNamecheapServer.Today.AddYears(1));

    /// <summary>
    /// Repeating a registration answers already applied with the same reference and buys the domain once.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        var context = new RegistrarRegisterContext(
            NamecheapSamples.Connection(),
            "fresh.com",
            1,
            true,
            false,
            [],
            NamecheapSamples.Contact());

        var first = await RegistrarContract.AssertRegisterIsIdempotentAsync(harness.Plugin, context);

        first.Value!.RegistrarRef.Should().Be("fresh.com");
        harness.Server.CountOf(NamecheapCommands.Create).Should().Be(1);
    }

    /// <summary>
    /// Repeating a transfer answers already applied and orders it once; the order is still being worked on.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());

        var first = await RegistrarContract.AssertTransferIsIdempotentAsync(harness.Plugin, context);

        first.Value!.RequiresPolling.Should().BeTrue();
        harness.Server.CountOf(NamecheapCommands.TransferCreate).Should().Be(1);
    }

    /// <summary>Repeating a renewal answers already applied and charges the account once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName, FakeNamecheapServer.Today.AddYears(1));
        var context = new RegistrarRenewContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            1,
            HeldExpiry);

        var first = await RegistrarContract.AssertRenewIsIdempotentAsync(harness.Plugin, context);

        first.Value!.ExpiresAt.Should().Be(HeldExpiry.AddYears(1));
        harness.Server.CountOf(NamecheapCommands.Renew).Should().Be(1);
    }

    /// <summary>Preparing an outgoing transfer unlocks the domain, and a repeat finds it unlocked.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task InitiateOutgoingTransfer_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).Locked = true;

        await RegistrarContract.AssertInitiateOutgoingTransferIsIdempotentAsync(
            harness.Plugin,
            NamecheapSamples.DomainContext());

        harness.Server.Domains.Single().Locked.Should().BeFalse();
        harness.Server.CountOf(NamecheapCommands.SetRegistrarLock).Should().Be(1);
    }

    /// <summary>Repeating a nameserver change sends it once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetNameservers_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        var context = new RegistrarNameserversContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            ["ns1.example.net", "ns2.example.net"]);

        await RegistrarContract.AssertSetNameserversIsIdempotentAsync(harness.Plugin, context);

        harness.Server.CountOf(NamecheapCommands.DnsSetCustom).Should().Be(1);
    }

    /// <summary>Repeating a privacy switch sends it once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetWhoisPrivacy_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.PrivacyId = "9001";
        domain.Registrant["EmailAddress"] = NamecheapSamples.ContactEmail;

        await RegistrarContract.AssertSetWhoisPrivacyIsIdempotentAsync(harness.Plugin, NamecheapSamples.Flag(true));

        harness.Server.CountOf(NamecheapCommands.PrivacyEnable).Should().Be(1);
    }

    /// <summary>Repeating a lock switch sends it once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetRegistrarLock_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        await RegistrarContract.AssertSetRegistrarLockIsIdempotentAsync(harness.Plugin, NamecheapSamples.Flag(true));

        harness.Server.CountOf(NamecheapCommands.SetRegistrarLock).Should().Be(1);
    }

    /// <summary>Repeating a contact change sends it once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        var context = new RegistrarContactContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            NamecheapSamples.Contact());

        await RegistrarContract.AssertSetContactIsIdempotentAsync(harness.Plugin, context);

        harness.Server.CountOf(NamecheapCommands.SetContacts).Should().Be(1);
    }

    /// <summary>Repeating the addition of a DNS record writes the zone once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddDnsRecord_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        var context = new RegistrarDnsRecordContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            NamecheapSamples.ARecord());

        await RegistrarContract.AssertAddDnsRecordIsIdempotentAsync(harness.Plugin, context);

        harness.Server.CountOf(NamecheapCommands.DnsSetHosts).Should().Be(1);
    }

    /// <summary>Repeating the change of a DNS record writes the zone once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdateDnsRecord_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).Hosts.Add(
            new NamecheapDnsHost("1", "www", "A", "192.0.2.10", 300, null));
        var context = new RegistrarDnsRecordUpdateContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            NamecheapSamples.ARecord(),
            NamecheapSamples.ARecord(value: "192.0.2.20"));

        await RegistrarContract.AssertUpdateDnsRecordIsIdempotentAsync(harness.Plugin, context);

        harness.Server.CountOf(NamecheapCommands.DnsSetHosts).Should().Be(1);
    }

    /// <summary>Deleting a record that is gone is a success, never not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteDnsRecord_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).Hosts.Add(
            new NamecheapDnsHost("1", "www", "A", "192.0.2.10", 300, null));
        var context = new RegistrarDnsRecordRemovalContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            NamecheapSamples.ARecord());

        await RegistrarContract.AssertDeleteDnsRecordIsIdempotentAsync(harness.Plugin, context);

        harness.Server.Domains.Single().Hosts.Should().BeEmpty();
        harness.Server.CountOf(NamecheapCommands.DnsSetHosts).Should().Be(1);
    }

    /// <summary>Switching e-mail forwarding off clears the rules once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetEmailForwarding_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).Forwards.Add(
            new NamecheapEmailForward("info", "inbox@example.test"));

        await RegistrarContract.AssertSetEmailForwardingIsIdempotentAsync(harness.Plugin, NamecheapSamples.Flag(false));

        harness.Server.Domains.Single().Forwards.Should().BeEmpty();
        harness.Server.CountOf(NamecheapCommands.DnsSetEmailForwarding).Should().Be(1);
    }

    /// <summary>Repeating the addition of a forwarding rule writes the rules once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddEmailForwardingRule_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        var context = new RegistrarEmailForwardingRuleContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            new RegistrarEmailForwardingRule("info", "inbox@example.test"));

        await RegistrarContract.AssertAddEmailForwardingRuleIsIdempotentAsync(harness.Plugin, context);

        harness.Server.CountOf(NamecheapCommands.DnsSetEmailForwarding).Should().Be(1);
    }

    /// <summary>Repeating the change of a forwarding rule writes the rules once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdateEmailForwardingRule_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).Forwards.Add(
            new NamecheapEmailForward("info", "old@example.test"));
        var context = new RegistrarEmailForwardingRuleContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            new RegistrarEmailForwardingRule("info", "new@example.test"));

        await RegistrarContract.AssertUpdateEmailForwardingRuleIsIdempotentAsync(harness.Plugin, context);

        harness.Server.CountOf(NamecheapCommands.DnsSetEmailForwarding).Should().Be(1);
    }

    /// <summary>Deleting a forwarding rule that is gone is a success.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteEmailForwardingRule_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).Forwards.Add(
            new NamecheapEmailForward("info", "inbox@example.test"));
        var context = new RegistrarEmailForwardingRemovalContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            "info");

        await RegistrarContract.AssertDeleteEmailForwardingRuleIsIdempotentAsync(harness.Plugin, context);

        harness.Server.CountOf(NamecheapCommands.DnsSetEmailForwarding).Should().Be(1);
    }

    /// <summary>Switching DNS management on delegates the domain once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetDnsManagement_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).OurDns = false;

        await RegistrarContract.AssertSetDnsManagementIsIdempotentAsync(harness.Plugin, NamecheapSamples.Flag(true));

        harness.Server.CountOf(NamecheapCommands.DnsSetDefault).Should().Be(1);
    }

    /// <summary>Every read of a held domain answers a value.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reads_AnswerValues()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        await RegistrarContract.AssertReadsAnswerValuesAsync(harness.Plugin, NamecheapSamples.DomainContext());
    }

    /// <summary>The WHOIS lookup of a held domain answers the record.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Whois_AnswersTheRecord()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        await RegistrarContract.AssertWhoisAnswersAsync(
            harness.Plugin,
            new RegistrarWhoisContext(NamecheapSamples.Connection(), NamecheapSamples.DomainName));
    }

    /// <summary>
    /// A domain the account does not hold is answered as not found by every operation that can say so.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnknownDomain_IsNotFound()
    {
        var harness = new NamecheapHarness();

        await RegistrarContract.AssertUnknownDomainIsNotFoundAsync(
            harness.Plugin,
            NamecheapSamples.DomainContext("unknown.example"));
    }

    /// <summary>The connection test answers instead of throwing, and counts the domains when it connects.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_Answers()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain("one.com");
        harness.Server.AddDomain("two.com");

        var result = await RegistrarContract.AssertTestConnectionAnswersAsync(
            harness.Plugin,
            new RegistrarTestConnectionContext(NamecheapSamples.Connection()));

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().Be(2);
    }

    /// <summary>
    /// The contexts and results the plugin handles print without the key, the account, the code or the contact.
    /// </summary>
    [Fact]
    public void Printing_HidesTheSecrets()
    {
        var connection = NamecheapSamples.Connection();
        var transfer = new RegistrarTransferContext(
            connection,
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());
        var parsed = NamecheapConnection.TryCreate(connection, NamecheapEndpoints.Live);

        RegistrarContract.AssertHidesSecrets(connection, NamecheapSamples.ApiKey, NamecheapSamples.ApiUser);
        RegistrarContract.AssertHidesSecrets(
            transfer,
            NamecheapSamples.EppCode,
            NamecheapSamples.ContactEmail,
            NamecheapSamples.ContactFirstName);
        RegistrarContract.AssertHidesSecrets(parsed!, NamecheapSamples.ApiKey, NamecheapSamples.ApiUser);
    }
}
