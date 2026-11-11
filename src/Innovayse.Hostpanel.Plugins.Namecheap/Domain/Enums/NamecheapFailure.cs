namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

/// <summary>
/// Why Namecheap did not do what a command asked, in the plugin's own terms. The application layer turns a value into
/// the
/// SDK's outcome or refusal reason; Namecheap's sentence is never kept.
/// </summary>
public enum NamecheapFailure
{
    /// <summary>The account holds no such domain, or the domain does not belong to the account.</summary>
    NotFound = 1,

    /// <summary>The name cannot be registered: it is taken or not offered.</summary>
    DomainUnavailable = 2,

    /// <summary>Namecheap does not sell or manage the top level domain through its API.</summary>
    TldNotSupported = 3,

    /// <summary>A contact detail was rejected or is missing.</summary>
    ContactInvalid = 4,

    /// <summary>A nameserver was rejected.</summary>
    NameserverInvalid = 5,

    /// <summary>A DNS record was rejected, for example because the zone is full.</summary>
    DnsRecordInvalid = 6,

    /// <summary>The account balance is too low to pay for the purchase.</summary>
    InsufficientFunds = 7,

    /// <summary>The credentials, the user or the calling address are not allowed to do this.</summary>
    AccessDenied = 8,

    /// <summary>Namecheap refused for a reason none of the other values describes.</summary>
    Other = 9,
}
