using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;

/// <summary>
/// The Namecheap XML API as the plugin uses it: one method per call, each answering a typed reply. Namecheap answers a
/// refusal with a normal reply, so a refusal is a <see cref="NamecheapReply"/> with a failure, not an exception. An
/// exception means the outcome is not known: the request failed, the answer was not Namecheap's API, the error number
/// is not a listed refusal, or a purchase was not confirmed.
/// </summary>
/// <remarks>
/// Every call throws <see cref="HttpRequestException"/> when Namecheap answered an error status,
/// <see cref="PluginHttpException"/> when the request did not complete or ran past its deadline, and
/// <see cref="NamecheapUnexpectedReplyException"/> when the answer was not what its API promises.
/// </remarks>
public interface INamecheapApi
{
    /// <summary>
    /// Turns the account the host saved into a connection the calls can use: the credentials are checked and the API
    /// address is chosen. Nothing is sent.
    /// </summary>
    /// <param name="connection">The account as the host hands it over.</param>
    /// <returns>
    /// The connection, or <see langword="null"/> when the account lacks a user, a key or a calling address, or the
    /// saved address is not safe to send to.
    /// </returns>
    NamecheapConnection? Resolve(RegistrarConnection connection);

    /// <summary>Asks whether a domain name can be registered. Premium names are reported as not available.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The availability, or a refusal.</returns>
    Task<NamecheapReply<RegistrarAvailability>> CheckAvailabilityAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Reads one page of the account's domain list.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="searchTerm">The keyword the names must contain, or <see langword="null"/> for every domain.</param>
    /// <param name="page">The page, from one.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or a refusal.</returns>
    Task<NamecheapReply<NamecheapDomainPage>> ListDomainsPageAsync(
        NamecheapConnection connection,
        string? searchTerm,
        int page,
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

    /// <summary>Looks for an incoming transfer of a domain name in one kind of Namecheap's transfer list.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="status">The kind of transfer to look among.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The name as the list spells it for exactly that name, an accepted reply without a value when the list holds
    /// none, or a refusal.
    /// </returns>
    Task<NamecheapReply<string>> FindTransferAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapTransferStatus status,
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
    /// <param name="contacts">The contact of each of the four roles.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmed purchase, or a refusal.</returns>
    Task<NamecheapReply<NamecheapPurchase>> RegisterDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        int years,
        bool whoisPrivacy,
        IReadOnlyList<string> nameservers,
        NamecheapContactSet contacts,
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
    /// Replaces the contacts of a domain, the contact of each of the four roles Namecheap takes.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="contacts">The contact of each role.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetContactAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapContactSet contacts,
        CancellationToken ct);

    /// <summary>Reads the nameservers of a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The nameservers, or a refusal.</returns>
    Task<NamecheapReply<IReadOnlyList<string>>> GetNameserversAsync(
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

    /// <summary>Reads every host record of a zone with its mail mode.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The zone, or a refusal.</returns>
    Task<NamecheapReply<NamecheapDnsZone>> GetHostsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Replaces every host record of a zone, in the mail mode the zone carries.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="zone">The complete zone.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal.</returns>
    Task<NamecheapReply> SetHostsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapDnsZone zone,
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

    /// <summary>
    /// Recovers an expired domain from its grace or redemption period, which Namecheap charges for. The purchase counts
    /// only when Namecheap confirms it.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmed purchase, or the refusal. A refusal means nothing was bought.</returns>
    /// <exception cref="Domain.NamecheapUnexpectedReplyException">
    /// The answer says <c>OK</c> but does not confirm the recovery: whether money was spent is not known.
    /// </exception>
    Task<NamecheapReply<NamecheapPurchase>> ReactivateDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct);

    /// <summary>Reads the funds of the account that an order can spend.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The balance, or the refusal.</returns>
    Task<NamecheapReply<NamecheapBalance>> GetBalanceAsync(NamecheapConnection connection, CancellationToken ct);
}
