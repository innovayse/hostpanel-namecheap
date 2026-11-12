using System.Globalization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure;

/// <summary>
/// The Namecheap XML API over the host's transport. Every call is a form encoded POST on a client from
/// <see cref="IPanelTransport"/>, so the host's address guard, timeouts and no retry rule apply. A retry is the
/// plugin's decision, made through the idempotency its operations promise.
/// </summary>
/// <remarks>
/// Namecheap's examples put the API key in the query string. This client sends the credentials and every parameter in
/// the body, so neither the key nor the account name can end up in an address, a proxy log or a client log; only the
/// command name is also put in the address, where it is no secret. Logs carry command names and error numbers only:
/// Namecheap's own sentence and the request address can echo a domain or an account.
/// </remarks>
internal sealed class NamecheapApiClient : INamecheapApi
{
    /// <summary>The first page of a paged list; Namecheap counts pages from one.</summary>
    private const int FirstPage = 1;

    /// <summary>The page size used to look a name up in a list; the most Namecheap allows.</summary>
    private const int ListPageSize = 100;

    /// <summary>The page size used to count the domains of the account; the least Namecheap allows.</summary>
    private const int CountPageSize = 10;

    /// <summary>The most pages read for one name before the answer is taken as not what Namecheap promises.</summary>
    private const int MaxListPages = 20;

    /// <summary>The number of bytes read from an answer at a time.</summary>
    private const int ReadChunkSize = 81920;

    /// <summary>The result element of a registration and the attribute that confirms it.</summary>
    private const string RegisterResult = "DomainCreateResult";

    /// <summary>The attribute that confirms a registration.</summary>
    private const string RegisteredAttribute = "Registered";

    /// <summary>The result element of an incoming transfer.</summary>
    private const string TransferResult = "DomainTransferCreateResult";

    /// <summary>The attribute that confirms an incoming transfer.</summary>
    private const string TransferAttribute = "Transfer";

    /// <summary>The result element of a renewal.</summary>
    private const string RenewResult = "DomainRenewResult";

    /// <summary>The attribute that confirms a renewal.</summary>
    private const string RenewAttribute = "Renew";

    /// <summary>The attribute that confirms a change.</summary>
    private const string SuccessAttribute = "IsSuccess";

    /// <summary>The attribute that confirms a nameserver change.</summary>
    private const string UpdatedAttribute = "Updated";

    /// <summary>The result element of a registrar lock change.</summary>
    private const string LockResult = "DomainSetRegistrarLockResult";

    /// <summary>The result element of a privacy switch on.</summary>
    private const string PrivacyEnableResult = "WhoisguardEnableResult";

    /// <summary>The result element of a privacy switch off.</summary>
    private const string PrivacyDisableResult = "WhoisguardDisableResult";

    /// <summary>The result element of a contact change.</summary>
    private const string ContactResult = "DomainSetContactResult";

    /// <summary>The result element of a custom nameserver change.</summary>
    private const string CustomNameserverResult = "DomainDNSSetCustomResult";

    /// <summary>The result element of a default nameserver change.</summary>
    private const string DefaultNameserverResult = "DomainDNSSetDefaultResult";

    /// <summary>The result element of a host record change.</summary>
    private const string HostsResult = "DomainDNSSetHostsResult";

    /// <summary>The result element of an e-mail forwarding change.</summary>
    private const string ForwardingResult = "DomainEmailForwardingResult";

    /// <summary>The host's transport; it hands out a fresh client for each call.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Structured logger for the outcome of each call.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NamecheapApiClient"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="logger">Logger for the outcome of each call.</param>
    public NamecheapApiClient(IPanelTransport transport, ILogger logger)
    {
        _transport = transport;
        _logger = logger;
    }

    /// <inheritdoc/>
    public NamecheapConnection? Resolve(RegistrarConnection connection)
    {
        var endpoint = NamecheapEndpoints.Resolve(connection.ApiUrl, connection.TestMode);
        return endpoint is null ? null : NamecheapConnection.TryCreate(connection, endpoint);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<RegistrarAvailability>> CheckAvailabilityAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.DomainList] = domain.Full,
        };
        return QueryAsync(
            connection,
            NamecheapCommands.Check,
            form,
            response => NamecheapDomainReader.ReadAvailability(response, domain.Full, NamecheapCommands.Check),
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">The request failed or Namecheap answered an error status.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or the list has more pages than are read.
    /// </exception>
    public async Task<NamecheapReply<NamecheapDomainSummary>> FindDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        for (var page = FirstPage; page <= MaxListPages; page++)
        {
            var form = ListForm(domain.Full, page, ListPageSize);
            var response = await SendAsync(connection, NamecheapCommands.GetList, form, ct);
            if (RefusalOf(response, NamecheapCommands.GetList) is { } failure)
            {
                return NamecheapReply<NamecheapDomainSummary>.Refused(failure);
            }

            var listing = NamecheapDomainReader.ReadList(response.CommandResponse, NamecheapCommands.GetList);

            // The search term matches parts of names too, so only the exact name is the domain.
            var match = listing.Items.FirstOrDefault(
                entry => string.Equals(entry.Name, domain.Full, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return NamecheapReply<NamecheapDomainSummary>.Answered(match);
            }

            if (IsLastPage(listing, page, ListPageSize))
            {
                return NamecheapReply<NamecheapDomainSummary>.Answered(null);
            }
        }

        throw new NamecheapUnexpectedReplyException(NamecheapCommands.GetList);
    }

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">The request failed or Namecheap answered an error status.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or the list has more pages than are read.
    /// </exception>
    public async Task<NamecheapReply<string>> FindTransferAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapTransferStatus status,
        CancellationToken ct)
    {
        for (var page = FirstPage; page <= MaxListPages; page++)
        {
            var form = ListForm(domain.Full, page, ListPageSize);
            form[NamecheapFields.ListType] = ListTypeOf(status);
            var response = await SendAsync(connection, NamecheapCommands.TransferGetList, form, ct);
            if (RefusalOf(response, NamecheapCommands.TransferGetList) is { } failure)
            {
                return NamecheapReply<string>.Refused(failure);
            }

            var listing = NamecheapDomainReader.ReadTransfers(
                response.CommandResponse,
                NamecheapCommands.TransferGetList);

            // The search term matches parts of names too, so only the exact name is the transfer.
            var match = listing.Items.FirstOrDefault(
                name => string.Equals(name, domain.Full, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return NamecheapReply<string>.Answered(match);
            }

            if (IsLastPage(listing, page, ListPageSize))
            {
                return NamecheapReply<string>.Answered(null);
            }
        }

        throw new NamecheapUnexpectedReplyException(NamecheapCommands.TransferGetList);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<NamecheapDomainInfo>> GetDomainInfoAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        return QueryAsync(
            connection,
            NamecheapCommands.GetInfo,
            DomainForm(domain),
            response => NamecheapDomainReader.ReadInfo(response, NamecheapCommands.GetInfo),
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<NamecheapPurchase>> RegisterDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        int years,
        bool whoisPrivacy,
        IReadOnlyList<string> nameservers,
        RegistrarContact contact,
        CancellationToken ct)
    {
        var form = DomainForm(domain);
        form[NamecheapFields.Years] = years.ToString(CultureInfo.InvariantCulture);
        form[NamecheapFields.AddFreeWhoisguard] = YesNo(whoisPrivacy);
        form[NamecheapFields.WgEnabled] = YesNo(whoisPrivacy);
        if (nameservers.Count > 0)
        {
            form[NamecheapFields.Nameservers] = string.Join(NamecheapFields.NameserverSeparator, nameservers);
        }

        NamecheapContactForm.Add(form, contact);
        return PurchaseAsync(
            connection,
            NamecheapCommands.Create,
            form,
            RegisterResult,
            RegisteredAttribute,
            _ => null,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<NamecheapPurchase>> TransferDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string eppCode,
        bool whoisPrivacy,
        CancellationToken ct)
    {
        var form = DomainForm(domain);
        form[NamecheapFields.Years] = NamecheapLimits.TransferYears.ToString(CultureInfo.InvariantCulture);
        form[NamecheapFields.EppCode] = NamecheapEppCode.ToWire(eppCode);
        form[NamecheapFields.AddFreeWhoisguard] = YesNo(whoisPrivacy);
        form[NamecheapFields.WgEnable] = YesNo(whoisPrivacy);
        return PurchaseAsync(
            connection,
            NamecheapCommands.TransferCreate,
            form,
            TransferResult,
            TransferAttribute,
            _ => null,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<NamecheapPurchase>> RenewDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        int years,
        CancellationToken ct)
    {
        var form = DomainForm(domain);
        form[NamecheapFields.Years] = years.ToString(CultureInfo.InvariantCulture);
        return PurchaseAsync(
            connection,
            NamecheapCommands.Renew,
            form,
            RenewResult,
            RenewAttribute,
            NamecheapDomainReader.ReadRenewedExpiry,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetRegistrarLockAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        bool locked,
        CancellationToken ct)
    {
        var form = DomainForm(domain);
        form[NamecheapFields.LockAction] = locked ? NamecheapFields.Lock : NamecheapFields.Unlock;
        return ChangeAsync(connection, NamecheapCommands.SetRegistrarLock, form, LockResult, SuccessAttribute, ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetPrivacyAsync(
        NamecheapConnection connection,
        string privacyId,
        bool enabled,
        string? forwardToEmail,
        CancellationToken ct)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.WhoisguardId] = privacyId,
        };
        if (enabled)
        {
            form[NamecheapFields.ForwardedToEmail] = forwardToEmail ?? string.Empty;
        }

        var command = enabled ? NamecheapCommands.PrivacyEnable : NamecheapCommands.PrivacyDisable;
        var result = enabled ? PrivacyEnableResult : PrivacyDisableResult;
        return ChangeAsync(connection, command, form, result, SuccessAttribute, ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<RegistrarContact>> GetContactAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        return QueryAsync(
            connection,
            NamecheapCommands.GetContacts,
            DomainForm(domain),
            response => NamecheapContactReader.ReadRegistrant(response, NamecheapCommands.GetContacts),
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetContactAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        RegistrarContact contact,
        CancellationToken ct)
    {
        var form = DomainForm(domain);
        NamecheapContactForm.Add(form, contact);
        return ChangeAsync(connection, NamecheapCommands.SetContacts, form, ContactResult, SuccessAttribute, ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<IReadOnlyList<string>>> GetNameserversAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        return QueryAsync(
            connection,
            NamecheapCommands.DnsGetList,
            SplitForm(domain),
            response => NamecheapDnsReader.ReadNameservers(response, NamecheapCommands.DnsGetList),
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetNameserversAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        IReadOnlyList<string> nameservers,
        CancellationToken ct)
    {
        var form = SplitForm(domain);
        form[NamecheapFields.Nameservers] = string.Join(NamecheapFields.NameserverSeparator, nameservers);
        return ChangeAsync(
            connection,
            NamecheapCommands.DnsSetCustom,
            form,
            CustomNameserverResult,
            UpdatedAttribute,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> UseDefaultNameserversAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        return ChangeAsync(
            connection,
            NamecheapCommands.DnsSetDefault,
            SplitForm(domain),
            DefaultNameserverResult,
            UpdatedAttribute,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<NamecheapDnsZone>> GetHostsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        return QueryAsync(
            connection,
            NamecheapCommands.DnsGetHosts,
            SplitForm(domain),
            response => NamecheapDnsReader.ReadHosts(response, NamecheapCommands.DnsGetHosts),
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetHostsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapDnsZone zone,
        CancellationToken ct)
    {
        var form = SplitForm(domain);
        if (zone.EmailType is { } mode)
        {
            form[NamecheapFields.EmailType] = mode;
        }

        for (var index = 0; index < zone.Hosts.Count; index++)
        {
            var host = zone.Hosts[index];
            form[Numbered(NamecheapFields.HostNamePrefix, index)] = host.Name;
            form[Numbered(NamecheapFields.RecordTypePrefix, index)] = host.Type;
            form[Numbered(NamecheapFields.AddressPrefix, index)] = host.Address;
            form[Numbered(NamecheapFields.TtlPrefix, index)] = host.Ttl.ToString(CultureInfo.InvariantCulture);
            if (host.IsMx && host.MxPref is { } priority)
            {
                form[Numbered(NamecheapFields.MxPrefPrefix, index)] = priority.ToString(CultureInfo.InvariantCulture);
            }
        }

        return ChangeAsync(connection, NamecheapCommands.DnsSetHosts, form, HostsResult, SuccessAttribute, ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<IReadOnlyList<NamecheapEmailForward>>> GetEmailForwardsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        return QueryAsync(
            connection,
            NamecheapCommands.DnsGetEmailForwarding,
            DomainForm(domain),
            response => NamecheapDnsReader.ReadForwards(response, NamecheapCommands.DnsGetEmailForwarding),
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetEmailForwardsAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        IReadOnlyList<NamecheapEmailForward> forwards,
        CancellationToken ct)
    {
        var form = DomainForm(domain);
        for (var index = 0; index < forwards.Count; index++)
        {
            form[Numbered(NamecheapFields.MailBoxPrefix, index)] = forwards[index].Mailbox;
            form[Numbered(NamecheapFields.ForwardToPrefix, index)] = forwards[index].ForwardTo;
        }

        return ChangeAsync(
            connection,
            NamecheapCommands.DnsSetEmailForwarding,
            form,
            ForwardingResult,
            SuccessAttribute,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<IReadOnlyList<RegistrarTldPricing>>> GetPricingAsync(
        NamecheapConnection connection,
        CancellationToken ct)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.ProductType] = NamecheapFields.DomainProduct,
        };
        return QueryAsync(
            connection,
            NamecheapCommands.GetPricing,
            form,
            response => NamecheapPricingReader.Read(response, NamecheapCommands.GetPricing),
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">The request failed or Namecheap answered an error status.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or does not say how many domains the account holds.
    /// </exception>
    public async Task<NamecheapReply<NamecheapAccountSummary>> GetAccountSummaryAsync(
        NamecheapConnection connection,
        CancellationToken ct)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.Page] = FirstPage.ToString(CultureInfo.InvariantCulture),
            [NamecheapFields.PageSize] = CountPageSize.ToString(CultureInfo.InvariantCulture),
        };

        var response = await SendAsync(connection, NamecheapCommands.GetList, form, ct);
        if (RefusalOf(response, NamecheapCommands.GetList) is { } failure)
        {
            return NamecheapReply<NamecheapAccountSummary>.Refused(failure);
        }

        var listing = NamecheapDomainReader.ReadList(response.CommandResponse, NamecheapCommands.GetList);
        var total = listing.TotalItems ?? throw new NamecheapUnexpectedReplyException(NamecheapCommands.GetList);
        return NamecheapReply<NamecheapAccountSummary>.Answered(new NamecheapAccountSummary(total));
    }

    /// <summary>Spells a switch the way Namecheap does.</summary>
    /// <param name="on">Whether the switch is on.</param>
    /// <returns><c>yes</c> or <c>no</c>.</returns>
    private static string YesNo(bool on)
    {
        return on ? NamecheapFields.Yes : NamecheapFields.No;
    }

    /// <summary>Names a numbered parameter: Namecheap numbers the records of a list from one.</summary>
    /// <param name="prefix">The name without its number.</param>
    /// <param name="index">The zero based position in the list.</param>
    /// <returns>The name with its number.</returns>
    private static string Numbered(string prefix, int index)
    {
        return prefix + (index + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Starts the parameters of a command that addresses a domain by its whole name.</summary>
    /// <param name="domain">The name.</param>
    /// <returns>The parameters.</returns>
    private static Dictionary<string, string> DomainForm(NamecheapDomainName domain)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.DomainName] = domain.Full,
        };
    }

    /// <summary>Starts the parameters of a command that addresses a domain by its two parts.</summary>
    /// <param name="domain">The name.</param>
    /// <returns>The parameters.</returns>
    private static Dictionary<string, string> SplitForm(NamecheapDomainName domain)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.Sld] = domain.Label,
            [NamecheapFields.Tld] = domain.Tld,
        };
    }

    /// <summary>Starts the parameters of a search in a paged list.</summary>
    /// <param name="searchTerm">The keyword.</param>
    /// <param name="page">The page, from one.</param>
    /// <param name="pageSize">The size of a page.</param>
    /// <returns>The parameters.</returns>
    private static Dictionary<string, string> ListForm(string searchTerm, int page, int pageSize)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.SearchTerm] = searchTerm,
            [NamecheapFields.Page] = page.ToString(CultureInfo.InvariantCulture),
            [NamecheapFields.PageSize] = pageSize.ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>Names the kind of transfer list that holds a kind of transfer.</summary>
    /// <param name="status">The kind of transfer.</param>
    /// <returns>The list type Namecheap filters its transfer list by.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not one the plugin asks for.</exception>
    private static string ListTypeOf(NamecheapTransferStatus status)
    {
        return status switch
        {
            NamecheapTransferStatus.InProgress => NamecheapFields.ListInProgress,
            NamecheapTransferStatus.Cancelled => NamecheapFields.ListCancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Not a kind of transfer list."),
        };
    }

    /// <summary>Tells whether a page is the last one of its list.</summary>
    /// <typeparam name="T">The kind of entry.</typeparam>
    /// <param name="listing">The page.</param>
    /// <param name="page">The page number, from one.</param>
    /// <param name="pageSize">The size of a page.</param>
    /// <returns>
    /// <see langword="true"/> when the page is empty, or the pages so far cover the size Namecheap reported, or
    /// Namecheap reported none and the page is not full.
    /// </returns>
    private static bool IsLastPage<T>(NamecheapPage<T> listing, int page, int pageSize)
    {
        if (listing.Items.Count == 0)
        {
            return true;
        }

        return listing.TotalItems is { } total ? page * pageSize >= total : listing.Items.Count < pageSize;
    }

    /// <summary>Sends a command and parses the envelope of the answer.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="parameters">The parameters of the command; not changed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed answer.</returns>
    /// <exception cref="HttpRequestException">The request failed or Namecheap answered an error status.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's envelope, or is larger than <see cref="NamecheapResponseLimit.Max"/>.
    /// </exception>
    private async Task<NamecheapResponse> SendAsync(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> parameters,
        CancellationToken ct)
    {
        // A copy, so the caller's parameters are never written to; the credentials are set last so a parameter of the
        // same name cannot replace them.
        var form = new Dictionary<string, string>(parameters, StringComparer.Ordinal)
        {
            [NamecheapFields.ApiUser] = connection.ApiUser,
            [NamecheapFields.ApiKey] = connection.ApiKey,
            [NamecheapFields.UserName] = connection.ApiUser,
            [NamecheapFields.ClientIp] = connection.ClientIp,
            [NamecheapFields.Command] = command,
        };

        var url = connection.Endpoint + "?" + NamecheapFields.Command + "=" + Uri.EscapeDataString(command);

        // The client is not disposed: the host owns the connection pool behind it.
        var client = _transport.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form) };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength > NamecheapResponseLimit.Max)
        {
            throw new NamecheapUnexpectedReplyException(command);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = await ReadWithinLimitAsync(stream, command, ct);
        using var body = new StreamReader(buffer);
        return NamecheapResponseReader.Read(body, command);
    }

    /// <summary>
    /// Reads an answer into memory, but never more than <see cref="NamecheapResponseLimit.Max"/> bytes: an answer
    /// that announced no length, or a false one, is refused as soon as it is seen to be larger, so it cannot fill the
    /// memory.
    /// </summary>
    /// <param name="source">The body of the answer.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body, positioned at its start.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The body is larger than the limit.</exception>
    private static async Task<MemoryStream> ReadWithinLimitAsync(Stream source, string command, CancellationToken ct)
    {
        // The XML reader limits characters to the same figure, which is the backstop for a multibyte body.
        var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkSize];
        int read;
        while ((read = await source.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > NamecheapResponseLimit.Max)
            {
                await buffer.DisposeAsync();
                throw new NamecheapUnexpectedReplyException(command);
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        return buffer;
    }

    /// <summary>Reads the refusal out of an answer and logs its number.</summary>
    /// <param name="response">The parsed answer.</param>
    /// <param name="command">The command that was sent.</param>
    /// <returns>The failure, or <see langword="null"/> when Namecheap did not refuse.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The error number is not one of the listed refusals, so what became of the command is not known.
    /// </exception>
    private NamecheapFailure? RefusalOf(NamecheapResponse response, string command)
    {
        if (response.ErrorNumber is not { } number)
        {
            return null;
        }

        var failure = NamecheapFailures.Classify(number);
        if (failure is null)
        {
            _logger.LogWarning("Namecheap answered {Command} with the unlisted error {ErrorNumber}.", command, number);
            throw new NamecheapUnexpectedReplyException(command);
        }

        _logger.LogWarning("Namecheap refused {Command} with error {ErrorNumber}.", command, number);
        return failure;
    }

    /// <summary>Runs a command that answers a value.</summary>
    /// <typeparam name="T">The value.</typeparam>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="form">The parameters.</param>
    /// <param name="read">Reads the value out of the <c>CommandResponse</c> element.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="HttpRequestException">The request failed or Namecheap answered an error status.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or its error number is not a listed refusal.
    /// </exception>
    private async Task<NamecheapReply<T>> QueryAsync<T>(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> form,
        Func<XElement?, T?> read,
        CancellationToken ct)
        where T : class
    {
        var response = await SendAsync(connection, command, form, ct);
        return RefusalOf(response, command) is { } failure
            ? NamecheapReply<T>.Refused(failure)
            : NamecheapReply<T>.Answered(read(response.CommandResponse));
    }

    /// <summary>
    /// Runs a command that changes something and answers nothing else; the change counts only when Namecheap confirms
    /// it.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="form">The parameters.</param>
    /// <param name="resultName">The result element.</param>
    /// <param name="confirmAttribute">The attribute that says the change was made.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer says <c>OK</c> but does not confirm the change.
    /// </exception>
    private async Task<NamecheapReply> ChangeAsync(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> form,
        string resultName,
        string confirmAttribute,
        CancellationToken ct)
    {
        var response = await SendAsync(connection, command, form, ct);
        if (RefusalOf(response, command) is { } failure)
        {
            return NamecheapReply.Refused(failure);
        }

        Confirmed(response, resultName, confirmAttribute, command);
        return NamecheapReply.Accepted;
    }

    /// <summary>Runs a command that buys something; the purchase counts only when Namecheap confirms it.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="form">The parameters.</param>
    /// <param name="resultName">The result element.</param>
    /// <param name="confirmAttribute">The attribute that says the purchase was made.</param>
    /// <param name="readExpiry">Reads the expiry out of the confirmed result element.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmed purchase, or the refusal. A refusal means nothing was bought.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer says <c>OK</c> but does not confirm the purchase: whether money was spent is not known.
    /// </exception>
    private async Task<NamecheapReply<NamecheapPurchase>> PurchaseAsync(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> form,
        string resultName,
        string confirmAttribute,
        Func<XElement, DateTimeOffset?> readExpiry,
        CancellationToken ct)
    {
        var response = await SendAsync(connection, command, form, ct);
        if (RefusalOf(response, command) is { } failure)
        {
            return NamecheapReply<NamecheapPurchase>.Refused(failure);
        }

        var result = Confirmed(response, resultName, confirmAttribute, command);
        return NamecheapReply<NamecheapPurchase>.Answered(new NamecheapPurchase(readExpiry(result)));
    }

    /// <summary>
    /// Finds the result element of a command when it confirms the work. An <c>OK</c> envelope is not proof on its own:
    /// only the confirming attribute set to true says it was done.
    /// </summary>
    /// <param name="response">The parsed answer.</param>
    /// <param name="resultName">The result element.</param>
    /// <param name="confirmAttribute">The confirming attribute.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The result element.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The result is missing or does not confirm.</exception>
    private static XElement Confirmed(
        NamecheapResponse response,
        string resultName,
        string confirmAttribute,
        string command)
    {
        var result = response.CommandResponse.Child(resultName);
        if (result is null || !NamecheapXml.IsTrue(result.Attr(confirmAttribute)))
        {
            throw new NamecheapUnexpectedReplyException(command);
        }

        return result;
    }
}
