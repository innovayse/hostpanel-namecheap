using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// The contact of each of the four roles Namecheap takes for a domain. A role the host sent no contact for holds the
/// registrant, so every role always has one. Each member is a <see cref="RegistrarContact"/>, which prints masked.
/// </summary>
/// <param name="Registrant">The registrant contact.</param>
/// <param name="Admin">The administrative contact.</param>
/// <param name="Tech">The technical contact.</param>
/// <param name="Billing">The billing contact.</param>
public sealed record NamecheapContactSet(
    RegistrarContact Registrant,
    RegistrarContact Admin,
    RegistrarContact Tech,
    RegistrarContact Billing)
{
    /// <summary>Builds the set from the registrant and the role contacts of a context.</summary>
    /// <param name="registrant">The registrant contact.</param>
    /// <param name="roles">The contacts of the other roles; a role without one uses the registrant.</param>
    /// <returns>The set.</returns>
    public static NamecheapContactSet From(RegistrarContact registrant, RegistrarRoleContacts roles)
    {
        return new NamecheapContactSet(
            registrant,
            roles.AdminOr(registrant),
            roles.TechnicalOr(registrant),
            roles.BillingOr(registrant));
    }

    /// <summary>Tells whether every role holds a contact that can be sent.</summary>
    /// <returns>
    /// <see langword="true"/> when <see cref="NamecheapContacts.IsComplete"/> holds for all four contacts.
    /// </returns>
    public bool IsComplete()
    {
        return NamecheapContacts.IsComplete(Registrant)
            && NamecheapContacts.IsComplete(Admin)
            && NamecheapContacts.IsComplete(Tech)
            && NamecheapContacts.IsComplete(Billing);
    }

    /// <summary>
    /// Tells whether the other three roles hold the same details as the registrant. Only the registrant can be read
    /// back from Namecheap, so only then does the stored registrant say whether the whole set is already in place.
    /// </summary>
    /// <returns><see langword="true"/> when no role differs from the registrant.</returns>
    public bool IsRegistrantOnly()
    {
        return NamecheapContacts.AreSame(Registrant, Admin)
            && NamecheapContacts.AreSame(Registrant, Tech)
            && NamecheapContacts.AreSame(Registrant, Billing);
    }
}
