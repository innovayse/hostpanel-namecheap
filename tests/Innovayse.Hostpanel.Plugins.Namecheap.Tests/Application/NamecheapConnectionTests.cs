using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// How the plugin treats the account the host hands it: an account that cannot be used is refused before anything is
/// sent, test mode never reaches the live API, and the credentials travel in the body of the request, never in its
/// address.
/// </summary>
public sealed class NamecheapConnectionTests
{
    /// <summary>An account with no key refuses a purchase, a change and a read, and sends nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AccountWithoutKey_IsRefusedAsAccessDenied_AndNothingIsSent()
    {
        var harness = new NamecheapHarness();
        var connection = NamecheapSamples.Connection(null, null, false);
        var order = new RegistrarRegisterContext(
            connection,
            "fresh.com",
            1,
            false,
            false,
            [],
            NamecheapSamples.Contact());

        var register = await harness.Plugin.RegisterAsync(order, CancellationToken.None);
        var change = await harness.Plugin.SetRegistrarLockAsync(
            new RegistrarFlagContext(connection, NamecheapSamples.Domain(), true),
            CancellationToken.None);
        var read = await harness.Plugin.GetContactAsync(
            new RegistrarDomainContext(connection, NamecheapSamples.Domain()),
            CancellationToken.None);
        var availability = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, "fresh.com"),
            CancellationToken.None);

        register.Outcome.Should().Be(PanelOperationOutcome.Refused);
        register.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        change.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        read.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        availability.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// An account with no calling address is refused like one with no key: Namecheap asks for the address with every
    /// command, and the manifest requires it.
    /// </summary>
    /// <param name="clientIp">The saved calling address.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task AccountWithoutCallingAddress_IsRefusedAsAccessDenied_AndNothingIsSent(string? clientIp)
    {
        var harness = new NamecheapHarness();
        var connection = new RegistrarConnection(
            NamecheapSamples.ApiUser,
            NamecheapSamples.ApiKey,
            null,
            clientIp,
            false);

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, "fresh.com"),
            CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The connection test of an account with no key says so and sends nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_WithoutKey_IsNotConfigured()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(NamecheapSamples.Connection(null, null, false)),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.NotConfigured);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>Without a saved address the live API is used, and the sandbox in test mode.</summary>
    /// <param name="testMode">Whether test mode is on.</param>
    /// <param name="expectedAddress">The address the request must go to.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(false, NamecheapEndpoints.Live)]
    [InlineData(true, NamecheapEndpoints.Sandbox)]
    public async Task DefaultAddress_FollowsTheMode(bool testMode, string expectedAddress)
    {
        var harness = new NamecheapHarness();
        var connection = NamecheapSamples.Connection(NamecheapSamples.ApiKey, null, testMode);

        await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, "fresh.com"),
            CancellationToken.None);

        harness.Server.Requests.Single().Url.Should().StartWith(expectedAddress);
    }

    /// <summary>Test mode with the live address saved is refused: the live API is never called in test mode.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestMode_WithTheLiveAddress_IsRefused()
    {
        var harness = new NamecheapHarness();
        var connection = NamecheapSamples.Connection(NamecheapSamples.ApiKey, NamecheapEndpoints.Live, true);

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, "fresh.com"),
            CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A saved address that is not https, or carries a query or user information, is refused.</summary>
    /// <param name="address">The saved address.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("http://api.namecheap.test/xml.response")]
    [InlineData("https://api.namecheap.test/xml.response?ApiKey=x")]
    [InlineData("https://user:pass@api.namecheap.test/xml.response")]
    [InlineData("not an address")]
    public async Task UnsafeSavedAddress_IsRefused(string address)
    {
        var harness = new NamecheapHarness();
        var connection = NamecheapSamples.Connection(NamecheapSamples.ApiKey, address, false);

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, "fresh.com"),
            CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A saved https address is used as it is.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SavedHttpsAddress_IsUsed()
    {
        var harness = new NamecheapHarness();
        var connection = NamecheapSamples.Connection(
            NamecheapSamples.ApiKey,
            "https://api.sandbox.example.test/xml.response",
            false);

        await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, "fresh.com"),
            CancellationToken.None);

        harness.Server.Requests.Single().Url.Should().StartWith("https://api.sandbox.example.test/xml.response");
    }

    /// <summary>
    /// The key and the account name are in the body of the request, never in its address; only the command name is.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Credentials_TravelInTheBody_NeverInTheAddress()
    {
        var harness = new NamecheapHarness();

        await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(NamecheapSamples.Connection(), "fresh.com"),
            CancellationToken.None);

        var request = harness.Server.Requests.Single();
        request.Url.Should().NotContain(NamecheapSamples.ApiKey)
            .And.NotContain(NamecheapSamples.ApiUser)
            .And.NotContain("ApiKey");
        request.Form[NamecheapFields.ApiKey].Should().Be(NamecheapSamples.ApiKey);
        request.Form[NamecheapFields.ApiUser].Should().Be(NamecheapSamples.ApiUser);
        request.Form[NamecheapFields.UserName].Should().Be(NamecheapSamples.ApiUser);
        request.Form[NamecheapFields.ClientIp].Should().Be("203.0.113.10");
        request.Form[NamecheapFields.Command].Should().Be(NamecheapCommands.Check);
        request.Url.Should().EndWith("?Command=" + NamecheapCommands.Check);
    }

    /// <summary>A domain name that is not a name with two labels is a domain the account does not hold.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NameWithoutADot_IsNotFound_AndNothingIsSent()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.SetRegistrarLockAsync(
            NamecheapSamples.Flag(true, "nodot"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A name with a comma would put several names into a list that Namecheap takes comma separated, so it is no name
    /// at all: a registration is refused as unavailable and nothing is sent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NameWithAComma_IsNotAName_AndNothingIsSent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain("one.com");
        harness.Server.AddDomain("two.com");

        var availability = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(NamecheapSamples.Connection(), "one.com,two.com"),
            CancellationToken.None);
        var read = await harness.Plugin.GetContactAsync(
            NamecheapSamples.DomainContext("one.com,two.com"),
            CancellationToken.None);

        availability.Value!.IsAvailable.Should().BeFalse();
        read.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.Requests.Should().BeEmpty();
    }
}
