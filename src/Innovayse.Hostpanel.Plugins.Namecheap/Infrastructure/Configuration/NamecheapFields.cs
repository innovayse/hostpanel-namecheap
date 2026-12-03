namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>
/// The names and fixed values of the parameters of the Namecheap API, written only in Infrastructure. The names of the
/// contact details are also the names of the elements of a registrant in an answer.
/// </summary>
internal static class NamecheapFields
{
    /// <summary>The API user, a global parameter.</summary>
    public const string ApiUser = "ApiUser";

    /// <summary>The API key, a global parameter. Secret: it travels in the body, never in the address.</summary>
    public const string ApiKey = "ApiKey";

    /// <summary>The account the command runs for, a global parameter that equals the API user.</summary>
    public const string UserName = "UserName";

    /// <summary>The allow-listed calling address, a global parameter.</summary>
    public const string ClientIp = "ClientIp";

    /// <summary>The command name, a global parameter.</summary>
    public const string Command = "Command";

    /// <summary>One domain name.</summary>
    public const string DomainName = "DomainName";

    /// <summary>A list of domain names.</summary>
    public const string DomainList = "DomainList";

    /// <summary>The first label of a domain name.</summary>
    public const string Sld = "SLD";

    /// <summary>The rest of a domain name.</summary>
    public const string Tld = "TLD";

    /// <summary>The number of years.</summary>
    public const string Years = "Years";

    /// <summary>Whether to add the free privacy subscription.</summary>
    public const string AddFreeWhoisguard = "AddFreeWhoisguard";

    /// <summary>Whether to switch the free privacy subscription on when a domain is registered.</summary>
    public const string WgEnabled = "WGEnabled";

    /// <summary>Whether to switch the free privacy subscription on when a domain is transferred in.</summary>
    public const string WgEnable = "WGenable";

    /// <summary>A comma separated list of nameservers.</summary>
    public const string Nameservers = "Nameservers";

    /// <summary>The authorization code of a transfer. Secret.</summary>
    public const string EppCode = "EPPCode";

    /// <summary>The wanted state of the registrar lock.</summary>
    public const string LockAction = "LockAction";

    /// <summary>The id of a privacy subscription.</summary>
    public const string WhoisguardId = "WhoisguardID";

    /// <summary>The address privacy mail is forwarded to.</summary>
    public const string ForwardedToEmail = "ForwardedToEmail";

    /// <summary>A keyword to look for in a list.</summary>
    public const string SearchTerm = "SearchTerm";

    /// <summary>The size of a page of a list.</summary>
    public const string PageSize = "PageSize";

    /// <summary>The page of a list.</summary>
    public const string Page = "Page";

    /// <summary>Which entries a list holds.</summary>
    public const string ListType = "ListType";

    /// <summary>The kind of product a price list is for.</summary>
    public const string ProductType = "ProductType";

    /// <summary>The prefix of the host name of numbered host records.</summary>
    public const string HostNamePrefix = "HostName";

    /// <summary>The prefix of the type of numbered host records.</summary>
    public const string RecordTypePrefix = "RecordType";

    /// <summary>The prefix of the value of numbered host records.</summary>
    public const string AddressPrefix = "Address";

    /// <summary>The prefix of the time to live of numbered host records.</summary>
    public const string TtlPrefix = "TTL";

    /// <summary>The prefix of the priority of numbered MX records.</summary>
    public const string MxPrefPrefix = "MXPref";

    /// <summary>The prefix of the mailbox of numbered forwarding rules.</summary>
    public const string MailBoxPrefix = "MailBox";

    /// <summary>The prefix of the destination of numbered forwarding rules.</summary>
    public const string ForwardToPrefix = "ForwardTo";

    /// <summary>The value of a switch that is on.</summary>
    public const string Yes = "yes";

    /// <summary>The value of a switch that is off.</summary>
    public const string No = "no";

    /// <summary>The lock action that locks the domain.</summary>
    public const string Lock = "LOCK";

    /// <summary>The lock action that unlocks the domain.</summary>
    public const string Unlock = "UNLOCK";

    /// <summary>The transfer list type that holds the transfers that are not finished.</summary>
    public const string ListInProgress = "INPROGRESS";

    /// <summary>The transfer list type that holds the transfers that were cancelled.</summary>
    public const string ListCancelled = "CANCELLED";

    /// <summary>The product type of domains, as a request names it.</summary>
    public const string DomainProduct = "DOMAIN";

    /// <summary>The first name of a contact: the end of the parameter of a role, the element of a registrant.</summary>
    public const string ContactFirstName = "FirstName";

    /// <summary>The last name of a contact.</summary>
    public const string ContactLastName = "LastName";

    /// <summary>The organization of a contact.</summary>
    public const string ContactOrganization = "OrganizationName";

    /// <summary>The e-mail address of a contact.</summary>
    public const string ContactEmail = "EmailAddress";

    /// <summary>The phone number of a contact.</summary>
    public const string ContactPhone = "Phone";

    /// <summary>The first address line of a contact.</summary>
    public const string ContactAddress1 = "Address1";

    /// <summary>The second address line of a contact.</summary>
    public const string ContactAddress2 = "Address2";

    /// <summary>The city of a contact.</summary>
    public const string ContactCity = "City";

    /// <summary>The state or province of a contact.</summary>
    public const string ContactState = "StateProvince";

    /// <summary>The postal code of a contact.</summary>
    public const string ContactPostalCode = "PostalCode";

    /// <summary>The country of a contact.</summary>
    public const string ContactCountry = "Country";

    /// <summary>The mail mode of a zone, which decides whether its mail exchanger records are kept.</summary>
    public const string EmailType = "EmailType";

    /// <summary>The separator of a list of nameservers.</summary>
    public const string NameserverSeparator = ",";

    /// <summary>The prefix that tells Namecheap an authorization code is base64 encoded.</summary>
    public const string Base64Prefix = "base64:";

    /// <summary>The prefix of the registrant contact fields.</summary>
    public const string RegistrantRole = "Registrant";

    /// <summary>The prefix of the technical contact fields.</summary>
    public const string TechRole = "Tech";

    /// <summary>The prefix of the administrative contact fields.</summary>
    public const string AdminRole = "Admin";

    /// <summary>
    /// The prefix of the billing contact fields; Namecheap calls the billing contact the auxiliary one.
    /// </summary>
    public const string BillingRole = "AuxBilling";

    /// <summary>The field that names a child nameserver.</summary>
    public const string Nameserver = "Nameserver";

    /// <summary>The field that carries the address of a child nameserver.</summary>
    public const string Ip = "IP";

    /// <summary>The field that carries the address a child nameserver had before a change.</summary>
    public const string OldIp = "OldIP";
}
