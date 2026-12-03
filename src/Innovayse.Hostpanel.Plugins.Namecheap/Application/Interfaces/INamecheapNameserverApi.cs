using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;

/// <summary>
/// The port to the child nameservers of Namecheap (the nameservers that live under a domain of the account). Every
/// method that changes something counts only when Namecheap confirmed it.
/// </summary>
public interface INamecheapNameserverApi
{
    /// <summary>Reads a child nameserver.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain the nameserver lives under.</param>
    /// <param name="hostName">The full name of the nameserver.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The nameserver, or the refusal. A nameserver that does not exist is a <c>NotFound</c> refusal.</returns>
    Task<NamecheapReply<NamecheapChildNameserver>> GetAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        CancellationToken ct);

    /// <summary>Creates a child nameserver.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain the nameserver lives under.</param>
    /// <param name="hostName">The full name of the nameserver.</param>
    /// <param name="address">The address of the nameserver.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    Task<NamecheapReply> CreateAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        string address,
        CancellationToken ct);

    /// <summary>Changes the address of a child nameserver.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain the nameserver lives under.</param>
    /// <param name="hostName">The full name of the nameserver.</param>
    /// <param name="oldAddress">The address the nameserver has now.</param>
    /// <param name="address">The address it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    Task<NamecheapReply> UpdateAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        string oldAddress,
        string address,
        CancellationToken ct);

    /// <summary>Deletes a child nameserver.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain the nameserver lives under.</param>
    /// <param name="hostName">The full name of the nameserver.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    Task<NamecheapReply> DeleteAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        CancellationToken ct);
}
