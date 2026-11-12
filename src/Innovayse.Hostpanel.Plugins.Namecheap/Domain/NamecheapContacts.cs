using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>The rules about a registrant contact that do not depend on how Namecheap spells it.</summary>
public static class NamecheapContacts
{
    /// <summary>
    /// Tells whether every detail Namecheap requires of a registrant is present. The state and the second address line
    /// are optional, as in the host this plugin was moved out of: not every country has a state.
    /// </summary>
    /// <param name="contact">The contact.</param>
    /// <returns><see langword="true"/> when the contact can be sent.</returns>
    public static bool IsComplete(RegistrarContact contact)
    {
        return !string.IsNullOrWhiteSpace(contact.FirstName)
            && !string.IsNullOrWhiteSpace(contact.LastName)
            && !string.IsNullOrWhiteSpace(contact.Email)
            && !string.IsNullOrWhiteSpace(contact.Phone)
            && !string.IsNullOrWhiteSpace(contact.Address1)
            && !string.IsNullOrWhiteSpace(contact.City)
            && !string.IsNullOrWhiteSpace(contact.PostalCode)
            && !string.IsNullOrWhiteSpace(contact.Country);
    }

    /// <summary>Tells whether two contacts hold the same details, ignoring case and surrounding white space.</summary>
    /// <param name="left">The first contact.</param>
    /// <param name="right">The second contact.</param>
    /// <returns>
    /// <see langword="true"/> when every member is the same; an absent organization or address line equals an empty
    /// one.
    /// </returns>
    public static bool AreSame(RegistrarContact left, RegistrarContact right)
    {
        return Same(left.FirstName, right.FirstName)
            && Same(left.LastName, right.LastName)
            && Same(left.Organization, right.Organization)
            && Same(left.Email, right.Email)
            && Same(left.Phone, right.Phone)
            && Same(left.Address1, right.Address1)
            && Same(left.Address2, right.Address2)
            && Same(left.City, right.City)
            && Same(left.State, right.State)
            && Same(left.PostalCode, right.PostalCode)
            && Same(left.Country, right.Country);
    }

    /// <summary>Compares two texts the way contacts are compared.</summary>
    /// <param name="left">The first text, or <see langword="null"/>.</param>
    /// <param name="right">The second text, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when they are equal after trimming, ignoring case.</returns>
    private static bool Same(string? left, string? right)
    {
        return string.Equals(
            (left ?? string.Empty).Trim(),
            (right ?? string.Empty).Trim(),
            StringComparison.OrdinalIgnoreCase);
    }
}
