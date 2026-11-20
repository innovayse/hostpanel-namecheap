using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How the answer to a request for the contacts of a domain is read.</summary>
public sealed class NamecheapContactReaderTests
{
    /// <summary>The command named in the exceptions.</summary>
    private const string Command = "namecheap.domains.getContacts";

    /// <summary>Wraps result elements in the envelope element the reader receives.</summary>
    /// <param name="inner">The XML inside <c>CommandResponse</c>.</param>
    /// <returns>The <c>CommandResponse</c> element.</returns>
    private static XElement Response(string inner)
    {
        return XElement.Parse($"<CommandResponse>{inner}</CommandResponse>");
    }

    /// <summary>The registrant is read with every detail, and an empty organisation or line is absent.</summary>
    [Fact]
    public void ReadRegistrant_ReadsTheDetails_AndTreatsEmptyOptionalLinesAsAbsent()
    {
        var response = Response(
            """
            <DomainContactsResult>
              <Registrant>
                <FirstName>Jane</FirstName><LastName>Doe</LastName><OrganizationName></OrganizationName>
                <EmailAddress>jane.doe@example.test</EmailAddress><Phone>+1.5550100123</Phone>
                <Address1>1 Example Street</Address1><Address2/><City>Springfield</City>
                <StateProvince>IL</StateProvince><PostalCode>62701</PostalCode><Country>US</Country>
              </Registrant>
              <Tech><FirstName>Other</FirstName></Tech>
            </DomainContactsResult>
            """);

        var contact = NamecheapContactReader.ReadRegistrant(response, Command).Present();

        contact.FirstName.Should().Be("Jane");
        contact.LastName.Should().Be("Doe");
        contact.Organization.Should().BeNull();
        contact.Email.Should().Be("jane.doe@example.test");
        contact.Phone.Should().Be("+1.5550100123");
        contact.Address1.Should().Be("1 Example Street");
        contact.Address2.Should().BeNull();
        contact.City.Should().Be("Springfield");
        contact.State.Should().Be("IL");
        contact.PostalCode.Should().Be("62701");
        contact.Country.Should().Be("US");
    }

    /// <summary>A filled organisation and second line are kept.</summary>
    [Fact]
    public void ReadRegistrant_KeepsAFilledOrganisationAndSecondLine()
    {
        var response = Response(
            """
            <DomainContactsResult><Registrant><OrganizationName>Acme Example</OrganizationName>
            <Address2>Flat 2</Address2></Registrant></DomainContactsResult>
            """);

        var contact = NamecheapContactReader.ReadRegistrant(response, Command).Present();

        contact.Organization.Should().Be("Acme Example");
        contact.Address2.Should().Be("Flat 2");
    }

    /// <summary>An answer with contacts but no registrant is no contact, not an error.</summary>
    [Fact]
    public void ReadRegistrant_WithoutARegistrant_IsNull()
    {
        var response = Response("<DomainContactsResult><Tech/></DomainContactsResult>");

        NamecheapContactReader.ReadRegistrant(response, Command).Should().BeNull();
    }

    /// <summary>An answer with no contacts result throws.</summary>
    [Fact]
    public void ReadRegistrant_WithoutAResult_Throws()
    {
        var act = () => NamecheapContactReader.ReadRegistrant(Response("<Other/>"), Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }
}
