using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>The operations about the account: the price list, the WHOIS record and the connection test.</summary>
public sealed class NamecheapAccountTests
{
    /// <summary>
    /// A price list in the shape Namecheap documents: the product type and the categories in lower case, a price for
    /// one year repeated under each duration with the fee that goes with it, one price with more decimals than money
    /// has, a product type of another kind and a category the SDK has no prices for.
    /// </summary>
    private const string PriceList = """
        <?xml version="1.0"?><ApiResponse xmlns="http://api.namecheap.com/xml.response" Status="OK"><CommandResponse>
        <UserGetPricingResult><ProductType Name="domains">
        <ProductCategory Name="register"><Product Name="com">
        <Price Duration="1" DurationType="YEAR" Price="6.005" AdditionalCost="0.20" Currency="USD" />
        <Price Duration="2" DurationType="YEAR" Price="6.005" AdditionalCost="0.20" Currency="USD" /></Product>
        </ProductCategory>
        <ProductCategory Name="renew"><Product Name="com">
        <Price Duration="1" DurationType="YEAR" Price="9.99" Currency="USD" /></Product><Product Name="net">
        <Price Duration="1" DurationType="YEAR" Price="11.50" Currency="USD" /></Product></ProductCategory>
        <ProductCategory Name="transfer"><Product Name="com">
        <Price Duration="1" DurationType="YEAR" Price="7.25" AdditionalCost="0.20" Currency="USD" /></Product>
        </ProductCategory>
        <ProductCategory Name="reactivate"><Product Name="com">
        <Price Duration="1" DurationType="YEAR" Price="99.99" Currency="USD" /></Product></ProductCategory>
        </ProductType>
        <ProductType Name="sslcertificate"><ProductCategory Name="register"><Product Name="org">
        <Price Duration="1" DurationType="YEAR" Price="500.00" Currency="USD" /></Product></ProductCategory>
        </ProductType></UserGetPricingResult></CommandResponse></ApiResponse>
        """;

    /// <summary>
    /// The price list is read exactly as written and each period is priced as a whole: the years times the price of a
    /// year plus its fee. Nothing is rounded, there is one entry per top level domain of domains, and only the three
    /// kinds of price are read.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Pricing_IsReadExactly_AndPricesTheWholePeriod()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = PriceList;

        var result = await harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var list = result.Value!;
        list.Select(entry => entry.Tld).Should().Equal("com", "net");
        var com = list[0];
        com.Currency.Should().Be("USD");
        com.Register[1].Should().Be(6.205m);
        com.Register[2].Should().Be(12.410m);
        com.Transfer[1].Should().Be(7.45m);
        com.Renew[1].Should().Be(9.99m);
        list[1].Register.Should().BeEmpty();
        list[1].Renew[1].Should().Be(11.50m);
    }

    /// <summary>The fake account answers the documented shape too, so the price list is read end to end.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Pricing_OfTheFakeAccount_IsReadInTheDocumentedShape()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        result.Value!.Single().Register[1].Should().Be(9.08m);
        harness.Server.Requests.Single().Form["ProductType"].Should().Be("DOMAIN");
    }

    /// <summary>A price that cannot be read stops the whole list instead of being skipped.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Pricing_WithAnUnreadablePrice_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = """
            <?xml version="1.0"?><ApiResponse Status="OK"><CommandResponse><UserGetPricingResult>
            <ProductType Name="domains"><ProductCategory Name="register"><Product Name="com">
            <Price Duration="1" DurationType="YEAR" Price="cheap" Currency="USD" /></Product></ProductCategory>
            </ProductType></UserGetPricingResult></CommandResponse></ApiResponse>
            """;

        var act = () => harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A fee that cannot be read stops the whole list too: the period would be priced too low.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Pricing_WithAnUnreadableFee_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = """
            <?xml version="1.0"?><ApiResponse Status="OK"><CommandResponse><UserGetPricingResult>
            <ProductType Name="domains"><ProductCategory Name="register"><Product Name="com">
            <Price Duration="1" DurationType="YEAR" Price="8.88" AdditionalCost="n/a" Currency="USD" /></Product>
            </ProductCategory></ProductType></UserGetPricingResult></CommandResponse></ApiResponse>
            """;

        var act = () => harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A price with no currency stops the list: a number without its currency is not a price.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Pricing_WithoutACurrency_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = """
            <?xml version="1.0"?><ApiResponse Status="OK"><CommandResponse><UserGetPricingResult>
            <ProductType Name="domains"><ProductCategory Name="register"><Product Name="com">
            <Price Duration="1" DurationType="YEAR" Price="8.88" /></Product></ProductCategory></ProductType>
            </UserGetPricingResult></CommandResponse></ApiResponse>
            """;

        var act = () => harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>
    /// The WHOIS record of a held domain names the registrant by organization, with the dates Namecheap reports.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Whois_OfAHeldDomain_NamesTheRegistrantAndTheDates()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.Registrant["FirstName"] = "Jane";
        domain.Registrant["LastName"] = "Doe";
        domain.Registrant["OrganizationName"] = "Acme Example";

        var result = await harness.Plugin.GetWhoisAsync(
            new RegistrarWhoisContext(NamecheapSamples.Connection(), NamecheapSamples.DomainName),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.Registrar.Should().Be("Namecheap");
        result.Value.Registrant.Should().Be("Acme Example");
        result.Value.CreatedAt.Should().Be(new DateTimeOffset(FakeNamecheapServer.Today));
        result.Value.ExpiresAt.Should().Be(new DateTimeOffset(domain.Expires));
        result.ToString().Should().NotContain("Acme Example");
    }

    /// <summary>
    /// A name the account does not hold is not found, because Namecheap's API has no lookup for other names.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Whois_OfAnotherName_IsNotFound()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.GetWhoisAsync(
            new RegistrarWhoisContext(NamecheapSamples.Connection(), "elsewhere.com"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// When the registrant cannot be read, the WHOIS record reports that refusal instead of a record with an empty
    /// registrant.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Whois_WhenTheRegistrantCannotBeRead_ReportsTheRefusal()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        harness.Server.FailWith(NamecheapCommands.GetContacts, "1017150");

        var result = await harness.Plugin.GetWhoisAsync(
            new RegistrarWhoisContext(NamecheapSamples.Connection(), NamecheapSamples.DomainName),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        result.Value.Should().BeNull();
    }

    /// <summary>A record without its dates is not made up: the call throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Whois_WithoutDates_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = """
            <?xml version="1.0"?><ApiResponse Status="OK"><CommandResponse>
            <DomainGetInfoResult DomainName="example.com"><DomainDetails /></DomainGetInfoResult></CommandResponse>
            </ApiResponse>
            """;

        var act = () => harness.Plugin.GetWhoisAsync(
            new RegistrarWhoisContext(NamecheapSamples.Connection(), NamecheapSamples.DomainName),
            CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A wrong key is an authentication failure, and the sentence of Namecheap is not repeated.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_WithAWrongKey_IsAuthenticationFailed()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(NamecheapSamples.Connection("another-invented-key", null, false)),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        result.Version.Should().BeNull();
        result.AccountCount.Should().BeNull();
        harness.LoggedText.Should().NotContain(FakeNamecheapServer.ErrorSentence)
            .And.NotContain("another-invented-key");
    }

    /// <summary>
    /// A server that does not answer, or answers something that is not Namecheap's API, is unreachable, never an
    /// exception.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_WhenNamecheapCannotBeReached_IsUnreachable()
    {
        var harness = new NamecheapHarness();
        harness.Server.Down = true;
        var down = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        harness.Server.Down = false;
        harness.Server.RawReply = "<html>not the API</html>";
        var notApi = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(NamecheapSamples.Connection()),
            CancellationToken.None);

        down.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
        notApi.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
    }

    /// <summary>A cancellation the caller asked for is not reported as an unreachable server.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_WhenTheCallerCancels_Throws()
    {
        var harness = new NamecheapHarness();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var act = () => harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(NamecheapSamples.Connection()),
            cancelled.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
