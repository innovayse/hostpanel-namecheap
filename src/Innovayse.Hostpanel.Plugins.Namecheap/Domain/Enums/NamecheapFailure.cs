namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

/// <summary>
/// Why Namecheap refused a command, in the plugin's own terms. Only the refusals Namecheap documents are listed; any
/// other error number is an unknown outcome and raises an exception instead. The application layer turns a value into
/// the SDK's outcome or refusal reason, and Namecheap's sentence is never kept.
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

    /// <summary>The credentials, the user or the calling address are not allowed to do this.</summary>
    AccessDenied = 7,
}
