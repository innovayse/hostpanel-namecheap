using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;

/// <summary>
/// The Namecheap XML API as the plugin uses it: one method per call, each answering a typed reply. Namecheap answers a
/// refusal with a normal reply, so a refusal is a <see cref="NamecheapReply"/> with a failure, not an exception. An
/// exception means the outcome is not known: the request failed, the answer was not Namecheap's API, or a purchase was
/// not confirmed.
/// </summary>
/// <remarks>
/// Every method throws <see cref="HttpRequestException"/> when the request failed or Namecheap answered an error
/// status,
/// and <see cref="NamecheapUnexpectedReplyException"/> when the answer was not what its API promises.
/// </remarks>
public interface INamecheapApi
{
    /// <summary>Asks whether a domain name can be registered. Premium names are reported as not available.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The availability, or a refusal.</returns>
    Task<NamecheapReply<RegistrarAvailability>> CheckAvailabilityAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Looks for a domain in the account's list.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The entry, an accepted reply without a value when the account does not list the name, or a refusal.
    /// </returns>
    Task<NamecheapReply<NamecheapDomainSummary>> FindDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Lists the incoming transfers of a domain name.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transfers of exactly that name (none is an empty list), or a refusal.</returns>
    Task<NamecheapReply<IReadOnlyList<NamecheapTransferEntry>>> ListTransfersAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Reads what Namecheap reports about a domain of the account.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The information, or a refusal (not found for a domain the account does not hold).</returns>
    Task<NamecheapReply<NamecheapDomainInfo>> GetDomainInfoAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>
    /// Registers a domain. The answer exists only when Namecheap confirmed that it registered the name.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="years">The period in years.</param>
    /// <param name="whoisPrivacy">Whether to add the free privacy subscription.</param>
    /// <param name="nameservers">The nameservers to delegate to, or an empty list for Namecheap's own.</param>
    /// <param name="contact">The contact, sent for all four roles.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmed purchase, or a refusal.</returns>
    Task<NamecheapReply<NamecheapPurchase>> RegisterDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        int years,
        bool whoisPrivacy,
        IReadOnlyList<string> nameservers,
        RegistrarContact contact,
        CancellationToken ct);

    /// <summary>
    /// Starts an incoming transfer. The answer exists only when Namecheap confirmed that it placed the order.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="eppCode">The authorization code of the current registrar. Secret.</param>
    /// <param name="whoisPrivacy">Whether to add the free privacy subscription.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmed order, or a refusal.</returns>
    Task<NamecheapReply<NamecheapPurchase>> TransferDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string eppCode,
        bool whoisPrivacy,
        CancellationToken ct);

    /// <summary>Renews a domain. The answer exists only when Namecheap confirmed the renewal.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="years">The number of years to add.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmed renewal, or a refusal.</returns>
    Task<NamecheapReply<NamecheapPurchase>> RenewDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        int years,
        CancellationToken ct);

    /// <summary>Switches the registrar lock.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="locked">The wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetRegistrarLockAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        bool locked,
        CancellationToken ct);

    /// <summary>Switches a privacy subscription.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="privacyId">The id of the subscription.</param>
    /// <param name="enabled">The wanted state.</param>
    /// <param name="forwardToEmail">
    /// The address privacy mail goes to; Namecheap asks for it when the subscription is switched on, and it is not sent
    /// when switching off.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetPrivacyAsync(
        NamecheapConnection connection,
        string privacyId,
        bool enabled,
        string? forwardToEmail,
        CancellationToken ct);

    /// <summary>Reads the registrant contact of a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The contact, an accepted reply without a value when the answer holds no registrant, or a refusal.
    /// </returns>
    Task<NamecheapReply<RegistrarContact>> GetContactAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>
    /// Replaces the contacts of a domain. Namecheap takes four roles and the same contact is sent for each.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="contact">The contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetContactAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        RegistrarContact contact,
        CancellationToken ct);

    /// <summary>Reads the nameservers of a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The nameservers, or a refusal.</returns>
    Task<NamecheapReply<NamecheapNameserverState>> GetNameserversAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Delegates a domain to custom nameservers.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="nameservers">The complete list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetNameserversAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        IReadOnlyList<string> nameservers,
        CancellationToken ct);

    /// <summary>Delegates a domain to Namecheap's own nameservers.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> UseDefaultNameserversAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Reads every host record of a zone.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, or a refusal.</returns>
    Task<NamecheapReply<IReadOnlyList<NamecheapDnsHost>>> GetHostsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Replaces every host record of a zone.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="hosts">The complete list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetHostsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        IReadOnlyList<NamecheapDnsHost> hosts,
        CancellationToken ct);

    /// <summary>Reads the e-mail forwarding rules of a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The rules, or a refusal.</returns>
    Task<NamecheapReply<IReadOnlyList<NamecheapEmailForward>>> GetEmailForwardsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Replaces the e-mail forwarding rules of a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="forwards">The complete list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetEmailForwardsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        IReadOnlyList<NamecheapEmailForward> forwards,
        CancellationToken ct);

    /// <summary>Reads the price list for domains.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per top level domain, or a refusal.</returns>
    Task<NamecheapReply<IReadOnlyList<RegistrarTldPricing>>> GetPricingAsync(
        NamecheapConnection connection,
        CancellationToken ct);

    /// <summary>Reads how many domains the account holds, which proves the credentials work.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The summary, or a refusal.</returns>
    Task<NamecheapReply<NamecheapAccountSummary>> GetAccountSummaryAsync(
        NamecheapConnection connection,
        CancellationToken ct);
}
