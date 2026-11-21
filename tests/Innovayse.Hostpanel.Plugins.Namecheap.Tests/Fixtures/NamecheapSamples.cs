using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>Invented accounts, contacts and records for the tests: none of them can work anywhere.</summary>
public static class NamecheapSamples
{
    /// <summary>The API user name of the invented account.</summary>
    public const string ApiUser = "test_user";

    /// <summary>The API key of the invented account.</summary>
    public const string ApiKey = "test-api-key-0000-invented";

    /// <summary>An authorization code made of letters and digits.</summary>
    public const string EppCode = "epp0secret0code1";

    /// <summary>The domain most tests work on.</summary>
    public const string DomainName = "example.com";

    /// <summary>The e-mail address of the sample contact.</summary>
    public const string ContactEmail = "jane.doe@example.test";

    /// <summary>The first name of the sample contact.</summary>
    public const string ContactFirstName = "Jane";

    /// <summary>Builds the saved account, with no address of its own and live mode.</summary>
    /// <returns>The connection.</returns>
    public static RegistrarConnection Connection()
    {
        return new RegistrarConnection(ApiUser, ApiKey, null, "203.0.113.10", false);
    }

    /// <summary>Builds the saved account with the given overrides.</summary>
    /// <param name="apiKey">The key, or <see langword="null"/> for none.</param>
    /// <param name="apiUrl">The saved address, or <see langword="null"/>.</param>
    /// <param name="testMode">Whether test mode is on.</param>
    /// <returns>The connection.</returns>
    public static RegistrarConnection Connection(string? apiKey, string? apiUrl, bool testMode)
    {
        return new RegistrarConnection(ApiUser, apiKey, apiUrl, "203.0.113.10", testMode);
    }

    /// <summary>Builds a contact with every detail a purchase needs.</summary>
    /// <returns>The contact.</returns>
    public static RegistrarContact Contact()
    {
        return new RegistrarContact(
            ContactFirstName,
            "Doe",
            "Acme Example",
            ContactEmail,
            "+1.5550100123",
            "1 Example Street",
            null,
            "Springfield",
            "IL",
            "62701",
            "US");
    }

    /// <summary>The e-mail address of the contact that differs from the sample contact.</summary>
    public const string OtherContactEmail = "tom.tech@example.test";

    /// <summary>
    /// Builds a complete contact whose details differ from <see cref="Contact"/> in every identifying field.
    /// </summary>
    /// <returns>The contact.</returns>
    public static RegistrarContact OtherContact()
    {
        return Contact() with { FirstName = "Tom", LastName = "Tech", Email = OtherContactEmail };
    }

    /// <summary>Addresses a domain the way the host does: by its name, which is also the reference.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The domain.</returns>
    public static RegistrarDomain Domain(string name = DomainName)
    {
        return new RegistrarDomain(name, name);
    }

    /// <summary>Builds the context of a call that needs only the account and a domain.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    public static RegistrarDomainContext DomainContext(string name = DomainName)
    {
        return new RegistrarDomainContext(Connection(), Domain(name));
    }

    /// <summary>Builds a flag context.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    public static RegistrarFlagContext Flag(bool enabled, string name = DomainName)
    {
        return new RegistrarFlagContext(Connection(), Domain(name), enabled);
    }

    /// <summary>Builds an address record.</summary>
    /// <param name="host">The host name.</param>
    /// <param name="value">The address.</param>
    /// <returns>The record, without an id.</returns>
    public static RegistrarDnsRecord ARecord(string host = "www", string value = "192.0.2.10")
    {
        return new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, host, value, 300, null);
    }
}
