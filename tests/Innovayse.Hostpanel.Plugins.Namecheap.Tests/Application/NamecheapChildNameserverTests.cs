using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>The child nameservers of a domain.</summary>
public sealed class NamecheapChildNameserverTests
{
    /// <summary>The name of the nameserver the tests use.</summary>
    private const string Host = "ns1.example.com";

    /// <summary>Builds the context of a create or an update.</summary>
    /// <param name="host">The nameserver name.</param>
    /// <param name="addresses">The addresses.</param>
    /// <returns>The context.</returns>
    private static RegistrarChildNameserverContext Context(string host, params string[] addresses)
    {
        return new RegistrarChildNameserverContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            host,
            addresses);
    }

    /// <summary>A nameserver is created once and a repeat is already applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Create_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);

        await RegistrarContract.AssertCreateChildNameserverIsIdempotentAsync(
            harness.Plugin,
            Context(Host, "192.0.2.53"));

        domain.ChildNameservers[Host].Should().Be("192.0.2.53");
        harness.Server.CountOf("namecheap.domains.ns.create").Should().Be(1);
    }

    /// <summary>A name that is not under the domain, or more than one address, is refused before anything is sent.</summary>
    /// <param name="host">The nameserver name.</param>
    /// <param name="address">The first address.</param>
    /// <param name="second">A second address, or empty.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("ns1.other.org", "192.0.2.53", "")]
    [InlineData("ns1.example.com", "not-an-address", "")]
    [InlineData("ns1.example.com", "192.0.2.53", "192.0.2.54")]
    public async Task Create_WithABadNameOrAddress_IsRefused(string host, string address, string second)
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        var addresses = second.Length == 0 ? new[] { address } : new[] { address, second };

        var result = await harness.Plugin.CreateChildNameserverAsync(Context(host, addresses), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        harness.Server.CountOf("namecheap.domains.ns.create").Should().Be(0);
    }

    /// <summary>A domain the account does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Create_OnAnUnknownDomain_IsNotFound()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.CreateChildNameserverAsync(
            Context(Host, "192.0.2.53"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>The address is replaced, telling Namecheap the old one, and a repeat is already applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Update_ReplacesTheAddress_AndIsIdempotent()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.ChildNameservers[Host] = "192.0.2.53";

        await RegistrarContract.AssertUpdateChildNameserverIsIdempotentAsync(
            harness.Plugin,
            Context(Host, "192.0.2.99"));

        domain.ChildNameservers[Host].Should().Be("192.0.2.99");
        harness.Server.CountOf("namecheap.domains.ns.update").Should().Be(1);
    }

    /// <summary>A nameserver is deleted once and a repeat finds it gone and is already applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Delete_IsIdempotent()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.ChildNameservers[Host] = "192.0.2.53";

        await RegistrarContract.AssertDeleteChildNameserverIsIdempotentAsync(
            harness.Plugin,
            new RegistrarChildNameserverRemovalContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                Host));

        domain.ChildNameservers.Should().BeEmpty();
        harness.Server.CountOf("namecheap.domains.ns.delete").Should().Be(1);
    }
}
