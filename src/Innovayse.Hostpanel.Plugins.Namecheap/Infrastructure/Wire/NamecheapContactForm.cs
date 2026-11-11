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
            form[role + "FirstName"] = contact.FirstName;
            form[role + "LastName"] = contact.LastName;
            form[role + "OrganizationName"] = contact.Organization ?? string.Empty;
            form[role + "EmailAddress"] = contact.Email;
            form[role + "Phone"] = contact.Phone;
            form[role + "Address1"] = contact.Address1;
            form[role + "Address2"] = contact.Address2 ?? string.Empty;
            form[role + "City"] = contact.City;
            form[role + "StateProvince"] = contact.State;
            form[role + "PostalCode"] = contact.PostalCode;
            form[role + "Country"] = contact.Country;
        }
    }
}
