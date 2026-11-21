using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The list of the domains the account holds, read for an import: one page per call, the cursor is the next page, and
/// following it to the end returns every domain once.
/// </summary>
public sealed class NamecheapDomainListTests
{
    /// <summary>More names than one page of 100 holds, fewer than two pages.</summary>
    private const int MoreThanOnePage = 150;

    /// <summary>Builds the context of a call for a cursor.</summary>
    /// <param name="cursor">The cursor, or <see langword="null"/> for the first page.</param>
    /// <returns>The context.</returns>
    private static RegistrarDomainListContext List(string? cursor)
    {
        return new RegistrarDomainListContext(NamecheapSamples.Connection(), cursor);
    }

    /// <summary>Following the cursor to the end returns every domain once, and the last page has no cursor.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_FollowingTheCursor_ReturnsEveryDomainOnce()
    {
        var harness = new NamecheapHarness();
        for (var number = 0; number < MoreThanOnePage; number++)
        {
            harness.Server.AddDomain("d" + number.ToString("D4", CultureInfo.InvariantCulture) + ".com");
        }

        var first = await harness.Plugin.ListDomainsAsync(List(null), CancellationToken.None);
        var second = await harness.Plugin.ListDomainsAsync(List(first.Value!.NextCursor), CancellationToken.None);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        first.Value.Domains.Should().HaveCount(100);
        first.Value.NextCursor.Should().Be("2");
        second.Value!.Domains.Should().HaveCount(50);
        second.Value.NextCursor.Should().BeNull();
        first.Value.Domains.Concat(second.Value.Domains).Select(listed => listed.Domain.Name)
            .Should().OnlyHaveUniqueItems().And.HaveCount(MoreThanOnePage);
    }

    /// <summary>A listed domain carries its name as the reference and its expiry, and no search term is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_AnswersTheNameTheReferenceAndTheExpiry_WithoutASearchTerm()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName, FakeNamecheapServer.Today.AddYears(2));

        var result = await harness.Plugin.ListDomainsAsync(List(null), CancellationToken.None);

        var listed = result.Value!.Domains.Single();
        listed.Domain.Name.Should().Be(NamecheapSamples.DomainName);
        listed.Domain.RegistrarRef.Should().Be(NamecheapSamples.DomainName);
        listed.ExpiresAt.Should().Be(new DateTimeOffset(FakeNamecheapServer.Today.AddYears(2)));
        result.Value.NextCursor.Should().BeNull();
        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.GetList).Form;
        form.Should().NotContainKey(NamecheapFields.SearchTerm);
        form[NamecheapFields.Page].Should().Be("1");
    }

    /// <summary>An account without a domain answers an empty last page.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_OfAnEmptyAccount_IsAnEmptyLastPage()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.ListDomainsAsync(List(null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.Domains.Should().BeEmpty();
        result.Value.NextCursor.Should().BeNull();
    }

    /// <summary>A cursor that is not a page number is refused before anything is sent.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task ListDomains_WithAMalformedCursor_IsRefusedAndNothingIsSent(string cursor)
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.ListDomainsAsync(List(cursor), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>An account that cannot be used is refused as access denied and nothing is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_WithAnAccountWithoutKey_IsRefusedAsAccessDenied()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.ListDomainsAsync(
            new RegistrarDomainListContext(NamecheapSamples.Connection(null, null, false), null),
            CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }
}
