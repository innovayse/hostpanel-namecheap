using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;

/// <summary>
/// Writes a contact into the parameters of a command, once for each of the four roles Namecheap takes.
/// </summary>
internal static class NamecheapContactForm
{
    /// <summary>
    /// Adds the contact. Namecheap's commands take a contact per role, and the host holds one contact, so every role
    /// gets it.
    /// </summary>
    /// <param name="form">The parameters of the command; written to.</param>
    /// <param name="contact">The contact. Personal data: it goes into the request body and nowhere else.</param>
    public static void Add(IDictionary<string, string> form, RegistrarContact contact)
    {
        foreach (var role in NamecheapFields.ContactRoles)
        {
            form[role + NamecheapFields.ContactFirstName] = contact.FirstName;
            form[role + NamecheapFields.ContactLastName] = contact.LastName;
            form[role + NamecheapFields.ContactOrganization] = contact.Organization ?? string.Empty;
            form[role + NamecheapFields.ContactEmail] = contact.Email;
            form[role + NamecheapFields.ContactPhone] = contact.Phone;
            form[role + NamecheapFields.ContactAddress1] = contact.Address1;
            form[role + NamecheapFields.ContactAddress2] = contact.Address2 ?? string.Empty;
            form[role + NamecheapFields.ContactCity] = contact.City;
            form[role + NamecheapFields.ContactState] = contact.State;
            form[role + NamecheapFields.ContactPostalCode] = contact.PostalCode;
            form[role + NamecheapFields.ContactCountry] = contact.Country;
        }
    }
}
