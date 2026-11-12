using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The e-mail forwarding operations. Namecheap replaces all rules on every write, so a change keeps the rules it did
/// not mean to touch; forwarding has no switch, so the switch is answered from the rules and the nameservers. The rules
/// are read and written in the shape the Namecheap SDK documents: the result element <c>DomainEmailForwardingResult</c>
/// and the destination in the <c>ForwardTo</c> attribute.
/// </summary>
public sealed class NamecheapEmailForwardingTests
{
    /// <summary>Builds a harness whose domain forwards two mailboxes.</summary>
    /// <returns>The harness and the domain.</returns>
    private static (NamecheapHarness Harness, FakeDomain Domain) WithRules()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.Forwards.Add(new NamecheapEmailForward("sales", "sales@destination.test"));
        domain.Forwards.Add(new NamecheapEmailForward("info", "info@destination.test"));
        return (harness, domain);
    }

    /// <summary>Builds a rule context.</summary>
    /// <param name="source">The source.</param>
    /// <param name="destination">The destination.</param>
    /// <returns>The context.</returns>
    private static RegistrarEmailForwardingRuleContext Rule(string source, string destination)
    {
        return new RegistrarEmailForwardingRuleContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            new RegistrarEmailForwardingRule(source, destination));
    }

    /// <summary>Adding a rule keeps the existing rules.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRule_MergesWithTheExistingRules()
    {
        var (harness, domain) = WithRules();

        var result = await harness.Plugin.AddEmailForwardingRuleAsync(
            Rule("support", "support@destination.test"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Forwards.Select(rule => rule.Mailbox).Should().Equal("sales", "info", "support");
        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.DnsSetEmailForwarding)
            .Form;
        form["MailBox3"].Should().Be("support");
        form["ForwardTo3"].Should().Be("support@destination.test");
    }

    /// <summary>
    /// The rules are read from the result element and the attributes Namecheap documents, so the destination is the
    /// <c>ForwardTo</c> attribute and not the text of the element.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRule_ReadsTheRulesFromTheDocumentedShape()
    {
        var (harness, domain) = WithRules();
        harness.Server.ReplyTo(
            NamecheapCommands.DnsGetEmailForwarding,
            """
            <?xml version="1.0"?><ApiResponse Status="OK" xmlns="http://api.namecheap.com/xml.response">
            <CommandResponse Type="namecheap.domains.dns.getEmailForwarding">
            <DomainEmailForwardingResult Domain="example.com">
            <Forward mailbox="info" ForwardTo="user@destination.test" />
            </DomainEmailForwardingResult></CommandResponse></ApiResponse>
            """);

        var result = await harness.Plugin.AddEmailForwardingRuleAsync(
            Rule("support", "support@destination.test"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Forwards.Select(rule => (rule.Mailbox, rule.ForwardTo)).Should().Equal(
            ("info", "user@destination.test"),
            ("support", "support@destination.test"));
    }

    /// <summary>A source that is a whole address is reduced to the mailbox, which is all Namecheap keeps.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRule_WithAWholeAddressAsTheSource_UsesTheMailbox()
    {
        var (harness, domain) = WithRules();

        await harness.Plugin.AddEmailForwardingRuleAsync(
            Rule("support@example.com", "support@destination.test"),
            CancellationToken.None);

        domain.Forwards.Select(rule => rule.Mailbox).Should().Equal("sales", "info", "support");
    }

    /// <summary>
    /// Adding a rule for a mailbox that has one replaces its destination, as the host's own provider did.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddRule_ForAMailboxThatHasOne_ReplacesTheDestination()
    {
        var (harness, domain) = WithRules();

        var result = await harness.Plugin.AddEmailForwardingRuleAsync(
            Rule("SALES", "other@destination.test"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Forwards.Should().HaveCount(2);
        domain.Forwards.Single(rule => rule.Mailbox == "sales").ForwardTo.Should().Be("other@destination.test");
    }

    /// <summary>Changing a rule that is not there is not found, and nothing is written.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdateRule_OfAMissingMailbox_IsNotFound()
    {
        var (harness, _) = WithRules();

        var result = await harness.Plugin.UpdateEmailForwardingRuleAsync(
            Rule("nobody", "x@destination.test"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.CountOf(NamecheapCommands.DnsSetEmailForwarding).Should().Be(0);
    }

    /// <summary>Deleting a rule removes only that rule.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteRule_RemovesOnlyThatRule()
    {
        var (harness, domain) = WithRules();

        var result = await harness.Plugin.DeleteEmailForwardingRuleAsync(
            new RegistrarEmailForwardingRemovalContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                "sales"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Forwards.Select(rule => rule.Mailbox).Should().Equal("info");
    }

    /// <summary>
    /// A change on a domain that is not on Namecheap's nameservers is refused, and nothing is written: the account list
    /// says so, so the rules are not even asked for.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_OnADomainWithCustomNameservers_IsRefused_AndNothingIsWritten()
    {
        var (harness, domain) = WithRules();
        domain.OurDns = false;

        var result = await harness.Plugin.AddEmailForwardingRuleAsync(
            Rule("support", "support@destination.test"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.CountOf(NamecheapCommands.DnsGetEmailForwarding).Should().Be(0);
        harness.Server.CountOf(NamecheapCommands.DnsSetEmailForwarding).Should().Be(0);
    }

    /// <summary>
    /// Switching forwarding on is available for a domain on Namecheap's nameservers and refused for one that is not.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Switch_On_FollowsTheNameservers()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain("hosted.com");
        harness.Server.AddDomain("custom.com").OurDns = false;

        var hosted = await harness.Plugin.SetEmailForwardingAsync(
            NamecheapSamples.Flag(true, "hosted.com"),
            CancellationToken.None);
        var custom = await harness.Plugin.SetEmailForwardingAsync(
            NamecheapSamples.Flag(true, "custom.com"),
            CancellationToken.None);

        hosted.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        custom.Outcome.Should().Be(PanelOperationOutcome.Refused);
        custom.Reason.Should().Be(RegistrarRefusalReason.Other);
    }

    /// <summary>Switching forwarding off removes every rule.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Switch_Off_RemovesEveryRule()
    {
        var (harness, domain) = WithRules();

        var result = await harness.Plugin.SetEmailForwardingAsync(NamecheapSamples.Flag(false), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.Forwards.Should().BeEmpty();
        harness.Server.Requests.Last().Form.Keys.Should().NotContain(
            key => key.StartsWith("MailBox", StringComparison.Ordinal));
    }
}
