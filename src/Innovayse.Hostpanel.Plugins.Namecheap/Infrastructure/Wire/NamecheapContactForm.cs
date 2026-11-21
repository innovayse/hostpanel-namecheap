using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;

/// <summary>
/// Writes the contacts into the parameters of a command, once for each of the four roles Namecheap takes.
/// </summary>
internal static class NamecheapContactForm
{
    /// <summary>Adds the contact of each role under its own prefix.</summary>
    /// <param name="form">The parameters of the command; written to.</param>
    /// <param name="contacts">The four contacts. Personal data: they go into the request body and nowhere else.</param>
    public static void Add(IDictionary<string, string> form, NamecheapContactSet contacts)
    {
        AddRole(form, NamecheapFields.RegistrantRole, contacts.Registrant);
        AddRole(form, NamecheapFields.TechRole, contacts.Tech);
        AddRole(form, NamecheapFields.AdminRole, contacts.Admin);
        AddRole(form, NamecheapFields.BillingRole, contacts.Billing);
    }

    /// <summary>Writes one contact under the prefix of its role.</summary>
    /// <param name="form">The parameters of the command; written to.</param>
    /// <param name="role">The prefix of the role.</param>
    /// <param name="contact">The contact of that role.</param>
    private static void AddRole(IDictionary<string, string> form, string role, RegistrarContact contact)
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
