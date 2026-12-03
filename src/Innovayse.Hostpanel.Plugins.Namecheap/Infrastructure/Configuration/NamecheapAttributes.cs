namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>
/// The names of the attributes of the answers of the Namecheap API, written only in Infrastructure. Namecheap spells
/// them with varying case, and the readers match them ignoring case, so these are the spellings of its published
/// examples.
/// </summary>
internal static class NamecheapAttributes
{
    /// <summary>The name of a domain, a product type, a category, a product or a nameserver record.</summary>
    public const string Name = "Name";

    /// <summary>The domain an availability check answers for.</summary>
    public const string Domain = "Domain";

    /// <summary>The domain a domain answer or a transfer belongs to.</summary>
    public const string DomainName = "DomainName";

    /// <summary>Whether the name can be registered.</summary>
    public const string Available = "Available";

    /// <summary>The error number of one name of an availability check; zero when there is none.</summary>
    public const string ErrorNo = "ErrorNo";

    /// <summary>Whether the name is a premium name, which an order must name the price of.</summary>
    public const string IsPremiumName = "IsPremiumName";

    /// <summary>When the registration of a domain ends, in the domain list.</summary>
    public const string Expires = "Expires";

    /// <summary>Whether the registrar lock of a domain is on.</summary>
    public const string IsLocked = "IsLocked";

    /// <summary>Whether a domain of the domain list uses Namecheap's own nameservers.</summary>
    public const string IsOurDns = "IsOurDNS";

    /// <summary>Whether the domain of a nameserver or host answer uses Namecheap's own nameservers.</summary>
    public const string IsUsingOurDns = "IsUsingOurDNS";

    /// <summary>Whether the privacy subscription of a domain is switched on.</summary>
    public const string Enabled = "Enabled";

    /// <summary>The id of a host record.</summary>
    public const string HostId = "HostId";

    /// <summary>The record type of a host record.</summary>
    public const string Type = "Type";

    /// <summary>The value of a host record.</summary>
    public const string Address = "Address";

    /// <summary>The time to live of a host record.</summary>
    public const string Ttl = "TTL";

    /// <summary>The priority of a host record.</summary>
    public const string MxPref = "MXPref";

    /// <summary>The mailbox of an e-mail forwarding rule.</summary>
    public const string Mailbox = "mailbox";

    /// <summary>The destination of an e-mail forwarding rule.</summary>
    public const string ForwardTo = "ForwardTo";

    /// <summary>The number of years of one price of the price list.</summary>
    public const string Duration = "Duration";

    /// <summary>The unit of the duration of one price.</summary>
    public const string DurationType = "DurationType";

    /// <summary>The price of one year of a product.</summary>
    public const string Price = "Price";

    /// <summary>The fee that goes with the price of one year, such as the ICANN fee.</summary>
    public const string AdditionalCost = "AdditionalCost";

    /// <summary>The currency of a price.</summary>
    public const string Currency = "Currency";

    /// <summary>Whether the registration of a listed domain has run out.</summary>
    public const string IsExpired = "IsExpired";

    /// <summary>The premium price of a registration in a check answer.</summary>
    public const string PremiumRegistrationPrice = "PremiumRegistrationPrice";

    /// <summary>The premium price of a renewal in a check answer.</summary>
    public const string PremiumRenewalPrice = "PremiumRenewalPrice";

    /// <summary>The attribute or element that carries an address of a child nameserver.</summary>
    public const string Ip = "IP";

    /// <summary>The attribute of a balance that is free to spend.</summary>
    public const string AvailableBalance = "AvailableBalance";
}
