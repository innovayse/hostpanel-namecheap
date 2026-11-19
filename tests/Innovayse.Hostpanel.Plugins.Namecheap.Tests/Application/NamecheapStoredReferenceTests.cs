using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// Domains the host registered before it switched to the plugin carry the reference the built in provider stored: the
/// number Namecheap gave the domain, or the name itself. These tests pin that such a domain keeps renewing and keeps
/// its stored reference, because the plugin addresses every command by the name and only hands the reference back.
/// </summary>
public sealed class NamecheapStoredReferenceTests
{
    /// <summary>A domain id as the built in provider stored it.</summary>
    private const string StoredDomainId = "48120377";

    /// <summary>Builds a domain the way the host sends one registered before the switch.</summary>
    /// <param name="registrarRef">The stored reference.</param>
    /// <returns>The domain.</returns>
    private static RegistrarDomain StoredDomain(string registrarRef)
    {
        return new RegistrarDomain(NamecheapSamples.DomainName, registrarRef);
    }

    /// <summary>A renewal of a domain stored with Namecheap's number renews by name and answers the stored number.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_OfADomainStoredWithItsNumber_RenewsByNameAndKeepsTheNumber()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName, FakeNamecheapServer.Today.AddYears(1));
        var context = new RegistrarRenewContext(
            NamecheapSamples.Connection(),
            StoredDomain(StoredDomainId),
            1,
            new DateTimeOffset(FakeNamecheapServer.Today.AddYears(1)));

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.RegistrarRef.Should().Be(StoredDomainId);
        var sent = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.Renew);
        sent.Form[NamecheapFields.DomainName].Should().Be(NamecheapSamples.DomainName);
        sent.Form.Values.Should().NotContain(StoredDomainId, "the stored number is never sent to Namecheap");
    }

    /// <summary>A repeated renewal of a domain stored with its number is recognised and not charged again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_OfAnAlreadyRenewedDomainStoredWithItsNumber_IsAlreadyApplied()
    {
        var harness = new NamecheapHarness();
        var held = new DateTimeOffset(FakeNamecheapServer.Today.AddYears(1));
        harness.Server.AddDomain(NamecheapSamples.DomainName, FakeNamecheapServer.Today.AddYears(2));
        var context = new RegistrarRenewContext(NamecheapSamples.Connection(), StoredDomain(StoredDomainId), 1, held);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RegistrarRef.Should().Be(StoredDomainId);
        harness.Server.CountOf(NamecheapCommands.Renew).Should().Be(0);
    }

    /// <summary>A domain stored with no usable reference is answered with its name, so the host never keeps an empty one.</summary>
    /// <param name="registrarRef">The stored reference that is blank.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Renew_OfADomainStoredWithABlankReference_AnswersTheName(string registrarRef)
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName, FakeNamecheapServer.Today.AddYears(1));
        var context = new RegistrarRenewContext(NamecheapSamples.Connection(), StoredDomain(registrarRef), 1, null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.RegistrarRef.Should().Be(NamecheapSamples.DomainName);
    }

    /// <summary>The order check of a domain stored with its number keeps the number.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckDomainActive_OfADomainStoredWithItsNumber_KeepsTheNumber()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        var context = new RegistrarDomainContext(NamecheapSamples.Connection(), StoredDomain(StoredDomainId));

        var result = await harness.Plugin.CheckDomainActiveAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.RegistrarRef.Should().Be(StoredDomainId);
    }
}
