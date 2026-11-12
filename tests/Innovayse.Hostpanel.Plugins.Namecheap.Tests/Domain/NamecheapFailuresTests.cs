using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>How error numbers of Namecheap's published list become failures, and which ones are no refusal.</summary>
public sealed class NamecheapFailuresTests
{
    /// <summary>The numbers of the published list map to the failure a caller can act on.</summary>
    /// <param name="number">The error number.</param>
    /// <param name="expected">The failure.</param>
    [Theory]
    [InlineData("2019166", NamecheapFailure.NotFound)]
    [InlineData("2016166", NamecheapFailure.NotFound)]
    [InlineData("3019166", NamecheapFailure.DomainUnavailable)]
    [InlineData("4019166", NamecheapFailure.DomainUnavailable)]
    [InlineData("2030280", NamecheapFailure.TldNotSupported)]
    [InlineData("2015182", NamecheapFailure.ContactInvalid)]
    [InlineData("2010324", NamecheapFailure.ContactInvalid)]
    [InlineData("2011168", NamecheapFailure.NameserverInvalid)]
    [InlineData("3013288", NamecheapFailure.DnsRecordInvalid)]
    [InlineData("2033409", NamecheapFailure.AccessDenied)]
    public void Classify_MapsTheListedNumbers(string number, NamecheapFailure expected)
    {
        NamecheapFailures.Classify(number).Should().Be(expected);
    }

    /// <summary>The authentication errors that are listed are access denied.</summary>
    /// <param name="number">The error number.</param>
    [Theory]
    [InlineData("1010101")]
    [InlineData("1011102")]
    [InlineData("1017150")]
    [InlineData("1019103")]
    public void Classify_ReadsTheListedAuthenticationNumbersAsAccessDenied(string number)
    {
        NamecheapFailures.Classify(number).Should().Be(NamecheapFailure.AccessDenied);
    }

    /// <summary>
    /// The numbers Namecheap documents as unknown or upstream errors, and any number that is not listed, are no
    /// refusal: they say nothing about whether the command was carried out. So are the two numbers whose meaning
    /// differs from command to command (<c>2030166</c> and <c>4011103</c>): a table with no command in it cannot read
    /// them, so they fail closed.
    /// </summary>
    /// <param name="number">The error number.</param>
    [Theory]
    [InlineData("5050900")]
    [InlineData("5050169")]
    [InlineData("5019169")]
    [InlineData("3050900")]
    [InlineData("3031510")]
    [InlineData("2528166")]
    [InlineData("1011150")]
    [InlineData("1059999")]
    [InlineData("2030166")]
    [InlineData("4011103")]
    [InlineData("0")]
    public void Classify_DoesNotTakeAnUnlistedNumberForARefusal(string number)
    {
        NamecheapFailures.Classify(number).Should().BeNull();
    }
}
