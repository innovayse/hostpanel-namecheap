using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>How error numbers of Namecheap's published list become failures.</summary>
public sealed class NamecheapFailuresTests
{
    /// <summary>The numbers of the published list map to the failure a caller can act on.</summary>
    /// <param name="number">The error number.</param>
    /// <param name="expected">The failure.</param>
    [Theory]
    [InlineData("2016166", NamecheapFailure.NotFound)]
    [InlineData("3019166", NamecheapFailure.DomainUnavailable)]
    [InlineData("4019166", NamecheapFailure.DomainUnavailable)]
    [InlineData("2030280", NamecheapFailure.TldNotSupported)]
    [InlineData("2015182", NamecheapFailure.ContactInvalid)]
    [InlineData("2010324", NamecheapFailure.ContactInvalid)]
    [InlineData("2011168", NamecheapFailure.NameserverInvalid)]
    [InlineData("3013288", NamecheapFailure.DnsRecordInvalid)]
    [InlineData("2030166", NamecheapFailure.AccessDenied)]
    [InlineData("2033409", NamecheapFailure.AccessDenied)]
    [InlineData("5050900", NamecheapFailure.Other)]
    [InlineData("0", NamecheapFailure.Other)]
    public void Classify_MapsTheKnownNumbers(string number, NamecheapFailure expected)
    {
        NamecheapFailures.Classify(number, NamecheapCommandKind.Query).Should().Be(expected);
    }

    /// <summary>Every authentication error is access denied, whatever the command.</summary>
    /// <param name="number">The error number.</param>
    [Theory]
    [InlineData("1010101")]
    [InlineData("1011102")]
    [InlineData("1017150")]
    [InlineData("1019103")]
    public void Classify_ReadsEveryAuthenticationNumberAsAccessDenied(string number)
    {
        NamecheapFailures.Classify(number, NamecheapCommandKind.Purchase).Should().Be(NamecheapFailure.AccessDenied);
        NamecheapFailures.IsAuthentication(number).Should().BeTrue();
    }

    /// <summary>
    /// The number the list uses for "domain not found" is read as too little balance only for a purchase.
    /// </summary>
    [Fact]
    public void Classify_ReadsTheAmbiguousNumberByTheKindOfCommand()
    {
        NamecheapFailures.Classify("2019166", NamecheapCommandKind.Query).Should().Be(NamecheapFailure.NotFound);
        NamecheapFailures.Classify(
            "2019166",
            NamecheapCommandKind.Purchase).Should().Be(NamecheapFailure.InsufficientFunds);
    }
}
