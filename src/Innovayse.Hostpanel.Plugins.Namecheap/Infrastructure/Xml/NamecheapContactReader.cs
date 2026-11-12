using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>Reads the answer to a request for the contacts of a domain.</summary>
internal static class NamecheapContactReader
{
    /// <summary>The element of the contacts answer.</summary>
    private const string ContactsResult = "DomainContactsResult";

    /// <summary>The element of the registrant.</summary>
    private const string Registrant = "Registrant";

    /// <summary>
    /// Reads the registrant contact. Personal data: it is returned to the caller and never logged here.
    /// </summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The contact, or <see langword="null"/> when the answer holds no registrant.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no contacts result.</exception>
    public static RegistrarContact? ReadRegistrant(XElement? response, string command)
    {
        var contacts = response.Child(ContactsResult) ?? throw new NamecheapUnexpectedReplyException(command);
        var registrant = contacts.Child(Registrant);
        if (registrant is null)
        {
            return null;
        }

        var organization = registrant.Child(NamecheapFields.ContactOrganization).Text();
        var address2 = registrant.Child(NamecheapFields.ContactAddress2).Text();

        return new RegistrarContact(
            registrant.Child(NamecheapFields.ContactFirstName).Text(),
            registrant.Child(NamecheapFields.ContactLastName).Text(),
            organization.Length == 0 ? null : organization,
            registrant.Child(NamecheapFields.ContactEmail).Text(),
            registrant.Child(NamecheapFields.ContactPhone).Text(),
            registrant.Child(NamecheapFields.ContactAddress1).Text(),
            address2.Length == 0 ? null : address2,
            registrant.Child(NamecheapFields.ContactCity).Text(),
            registrant.Child(NamecheapFields.ContactState).Text(),
            registrant.Child(NamecheapFields.ContactPostalCode).Text(),
            registrant.Child(NamecheapFields.ContactCountry).Text());
    }
}
