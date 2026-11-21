using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>
/// The contacts of the four roles: the fallback to the registrant, completeness and the registrant only check.
/// </summary>
public sealed class NamecheapContactSetTests
{
    /// <summary>A role without a contact holds the registrant, and a role with one holds its own.</summary>
    [Fact]
    public void From_FallsBackToTheRegistrantForARoleWithoutAContact()
    {
        var registrant = NamecheapSamples.Contact();
        var tech = NamecheapSamples.OtherContact();

        var set = NamecheapContactSet.From(registrant, new RegistrarRoleContacts(null, tech, null));

        set.Registrant.Should().Be(registrant);
        set.Admin.Should().Be(registrant);
        set.Tech.Should().Be(tech);
        set.Billing.Should().Be(registrant);
    }

    /// <summary>A set is complete only when every role holds a complete contact.</summary>
    [Fact]
    public void IsComplete_RequiresEveryRole()
    {
        var incomplete = NamecheapSamples.OtherContact() with { Email = string.Empty };

        NamecheapContactSet.From(NamecheapSamples.Contact(), RegistrarRoleContacts.None).IsComplete().Should().BeTrue();
        NamecheapContactSet.From(NamecheapSamples.Contact(), new RegistrarRoleContacts(null, incomplete, null))
            .IsComplete().Should().BeFalse();
        NamecheapContactSet.From(NamecheapSamples.Contact() with { City = " " }, RegistrarRoleContacts.None)
            .IsComplete().Should().BeFalse();
    }

    /// <summary>
    /// The set is registrant only when no role differs from the registrant, however the same details are spelled.
    /// </summary>
    [Fact]
    public void IsRegistrantOnly_IsFalseWhenARoleDiffers()
    {
        var sameInOtherCase = NamecheapSamples.Contact() with { FirstName = " JANE " };

        NamecheapContactSet.From(NamecheapSamples.Contact(), RegistrarRoleContacts.None).IsRegistrantOnly()
            .Should().BeTrue();
        NamecheapContactSet.From(NamecheapSamples.Contact(), new RegistrarRoleContacts(sameInOtherCase, null, null))
            .IsRegistrantOnly().Should().BeTrue();
        NamecheapContactSet.From(
                NamecheapSamples.Contact(),
                new RegistrarRoleContacts(null, null, NamecheapSamples.OtherContact()))
            .IsRegistrantOnly().Should().BeFalse();
    }

    /// <summary>The set prints masked, because every contact does.</summary>
    [Fact]
    public void ToString_NeverPrintsAContactDetail()
    {
        var text = NamecheapContactSet.From(NamecheapSamples.Contact(), RegistrarRoleContacts.None).ToString();

        text.Should().NotContain(NamecheapSamples.ContactEmail);
    }

    /// <summary>Registry attributes cannot be sent, so only an empty set is sendable.</summary>
    [Fact]
    public void ExtendedAttributes_AreSendableOnlyWhenThereAreNone()
    {
        var withNexus = new Dictionary<string, string> { ["nexus"] = "c11" };

        NamecheapExtendedAttributes.AreSendable(new Dictionary<string, string>()).Should().BeTrue();
        NamecheapExtendedAttributes.AreSendable(withNexus).Should().BeFalse();
    }
}
