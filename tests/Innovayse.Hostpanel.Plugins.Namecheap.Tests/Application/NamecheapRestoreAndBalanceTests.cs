using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>The restore of an expired domain and the read of the account balance.</summary>
public sealed class NamecheapRestoreAndBalanceTests
{
    /// <summary>An expired domain is restored once and answers its new expiry.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Restore_OfAnExpiredDomain_ReactivatesIt()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.IsExpired = true;

        var result = await harness.Plugin.RestoreDomainAsync(NamecheapSamples.DomainContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.ExpiresAt.Should().NotBeNull();
        domain.IsExpired.Should().BeFalse();
        harness.Server.CountOf("namecheap.domains.reactivate").Should().Be(1);
    }

    /// <summary>A repeat of a restore is already applied and is never charged again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Restore_Repeated_IsAlreadyAppliedAndChargesOnce()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).IsExpired = true;

        var first = await RegistrarContract.AssertRestoreIsIdempotentAsync(
            harness.Plugin,
            NamecheapSamples.DomainContext());

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.CountOf("namecheap.domains.reactivate").Should().Be(1);
    }

    /// <summary>A domain the account does not hold is not found, and nothing is bought.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Restore_OfAnUnknownDomain_IsNotFound()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.RestoreDomainAsync(NamecheapSamples.DomainContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>The balance is the amount free to spend, read with its thousands separator.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Balance_IsTheAvailableAmount()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.GetBalanceAsync(
            new RegistrarBalanceContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Should().Be(new RegistrarBalance("USD", 1234.50m));
    }

    /// <summary>An account that cannot be used is refused as access denied and nothing is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Balance_OfAnUnusableAccount_IsAccessDenied()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.GetBalanceAsync(
            new RegistrarBalanceContext(NamecheapSamples.Connection(null, null, false)),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }
}
