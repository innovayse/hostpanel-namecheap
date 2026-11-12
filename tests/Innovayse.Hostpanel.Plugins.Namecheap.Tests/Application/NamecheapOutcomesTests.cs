using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Application;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>How a failure of Namecheap becomes a refusal reason of the SDK, and that nothing is guessed.</summary>
public sealed class NamecheapOutcomesTests
{
    /// <summary>Every failure the plugin lists maps to the reason a caller can act on.</summary>
    /// <param name="failure">The failure.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData(NamecheapFailure.NotFound, RegistrarRefusalReason.Other)]
    [InlineData(NamecheapFailure.DomainUnavailable, RegistrarRefusalReason.DomainUnavailable)]
    [InlineData(NamecheapFailure.TldNotSupported, RegistrarRefusalReason.TldNotSupported)]
    [InlineData(NamecheapFailure.ContactInvalid, RegistrarRefusalReason.ContactInvalid)]
    [InlineData(NamecheapFailure.NameserverInvalid, RegistrarRefusalReason.NameserverInvalid)]
    [InlineData(NamecheapFailure.DnsRecordInvalid, RegistrarRefusalReason.DnsRecordInvalid)]
    [InlineData(NamecheapFailure.AccessDenied, RegistrarRefusalReason.AccessDenied)]
    public void ReasonOf_MapsEveryListedFailure(NamecheapFailure failure, RegistrarRefusalReason expected)
    {
        NamecheapOutcomes.ReasonOf(failure).Should().Be(expected);
    }

    /// <summary>
    /// The guard for a new enum member: it fails when a failure is added to the enum and not to the mapping, and says
    /// nothing about the reason each member maps to, which the theory above pins.
    /// </summary>
    [Fact]
    public void ReasonOf_CoversEveryMemberOfTheEnum()
    {
        foreach (var failure in Enum.GetValues<NamecheapFailure>())
        {
            var act = () => NamecheapOutcomes.ReasonOf(failure);

            act.Should().NotThrow(failure.ToString());
        }
    }

    /// <summary>A value that is no failure of the enum is not turned into a reason.</summary>
    [Fact]
    public void ReasonOf_WithAValueThatIsNoFailure_Throws()
    {
        var act = () => NamecheapOutcomes.ReasonOf((NamecheapFailure)int.MaxValue);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
