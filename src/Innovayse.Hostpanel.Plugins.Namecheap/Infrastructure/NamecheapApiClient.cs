using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Http;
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
/// The Namecheap XML API behind the port of the application. Each operation names its command, takes its parameters
/// from <see cref="NamecheapForms"/>, sends them through <see cref="NamecheapRequestSender"/> and reads the answer with
/// the readers of <c>Infrastructure/Xml</c> and <see cref="NamecheapAnswers"/>. A retry is the plugin's decision, made
/// through the idempotency its operations promise.
/// </summary>
/// <remarks>
/// Logs carry command names and error numbers only: Namecheap's own sentence and the request address can echo a domain
/// or an account.
/// </remarks>
internal sealed class NamecheapApiClient : INamecheapApi
{
    /// <summary>Builds and sends the requests.</summary>
    private readonly NamecheapRequestSender _sender;

    /// <summary>Decides what a parsed answer means.</summary>
    private readonly NamecheapAnswers _answers;

    /// <summary>Initializes a new instance of the <see cref="NamecheapApiClient"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="logger">Logger for the outcome of each call.</param>
    public NamecheapApiClient(IPanelTransport transport, ILogger logger)
    {
        _sender = new NamecheapRequestSender(transport);
        _answers = new NamecheapAnswers(logger);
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
        return QueryAsync(
            connection,
            NamecheapCommands.Check,
            NamecheapForms.Check(domain),
            response => NamecheapDomainReader.ReadAvailability(response, domain.Full, NamecheapCommands.Check),
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">Namecheap answered an error status.</exception>
    /// <exception cref="PluginHttpException">The request did not complete or ran past its deadline.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or the list has more pages than are read.
    /// </exception>
    public async Task<NamecheapReply<NamecheapDomainSummary>> FindDomainAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        for (var page = NamecheapPaging.FirstPage; page <= NamecheapPaging.MaxListPages; page++)
        {
            var listed = await ListDomainsPageAsync(connection, domain.Full, page, ct);
            if (listed.Failure is { } failure)
            {
                return NamecheapReply<NamecheapDomainSummary>.Refused(failure);
            }

            var listing = listed.Require();

            // The search term matches parts of names too, so only the exact name is the domain.
            var match = listing.Items.FirstOrDefault(
                entry => string.Equals(entry.Name, domain.Full, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return NamecheapReply<NamecheapDomainSummary>.Answered(match);
            }

            if (listing.IsLast)
            {
                return NamecheapReply<NamecheapDomainSummary>.Answered(null);
            }
        }

        throw new NamecheapUnexpectedReplyException(NamecheapCommands.GetList);
    }

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">Namecheap answered an error status.</exception>
    /// <exception cref="PluginHttpException">The request did not complete or ran past its deadline.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer is not Namecheap's.</exception>
    public async Task<NamecheapReply<NamecheapDomainPage>> ListDomainsPageAsync(
        NamecheapConnection connection,
        string? searchTerm,
        int page,
        CancellationToken ct)
    {
        var form = NamecheapForms.List(searchTerm, page, NamecheapPaging.ListPageSize);
        var response = await _sender.SendAsync(connection, NamecheapCommands.GetList, form, ct);
        if (_answers.RefusalOf(response, NamecheapCommands.GetList) is { } failure)
        {
            return NamecheapReply<NamecheapDomainPage>.Refused(failure);
        }

        var listing = NamecheapDomainReader.ReadList(response.CommandResponse, NamecheapCommands.GetList);
        return NamecheapReply<NamecheapDomainPage>.Answered(
            new NamecheapDomainPage(
                listing.Items,
                NamecheapAnswers.IsLastPage(listing, page, NamecheapPaging.ListPageSize)));
    }

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">Namecheap answered an error status.</exception>
    /// <exception cref="PluginHttpException">The request did not complete or ran past its deadline.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or the list has more pages than are read.
    /// </exception>
    public async Task<NamecheapReply<string>> FindTransferAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapTransferStatus status,
        CancellationToken ct)
    {
        for (var page = NamecheapPaging.FirstPage; page <= NamecheapPaging.MaxListPages; page++)
        {
            var form = NamecheapForms.TransferList(domain, page, status);
            var response = await _sender.SendAsync(connection, NamecheapCommands.TransferGetList, form, ct);
            if (_answers.RefusalOf(response, NamecheapCommands.TransferGetList) is { } failure)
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

            if (NamecheapAnswers.IsLastPage(listing, page, NamecheapPaging.ListPageSize))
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
            NamecheapForms.Domain(domain),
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
        NamecheapContactSet contacts,
        CancellationToken ct)
    {
        return PurchaseAsync(
            connection,
            NamecheapCommands.Create,
            NamecheapForms.Register(domain, years, whoisPrivacy, nameservers, contacts),
            NamecheapResults.Register,
            NamecheapResults.Registered,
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
        return PurchaseAsync(
            connection,
            NamecheapCommands.TransferCreate,
            NamecheapForms.Transfer(domain, eppCode, whoisPrivacy),
            NamecheapResults.Transfer,
            NamecheapResults.Transferred,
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
        return PurchaseAsync(
            connection,
            NamecheapCommands.Renew,
            NamecheapForms.Renew(domain, years),
            NamecheapResults.Renew,
            NamecheapResults.Renewed,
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
        return ChangeAsync(
            connection,
            NamecheapCommands.SetRegistrarLock,
            NamecheapForms.RegistrarLock(domain, locked),
            NamecheapResults.Lock,
            NamecheapResults.Success,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetPrivacyAsync(
        NamecheapConnection connection,
        string privacyId,
        bool enabled,
        string? forwardToEmail,
        CancellationToken ct)
    {
        var command = enabled ? NamecheapCommands.PrivacyEnable : NamecheapCommands.PrivacyDisable;
        var result = enabled ? NamecheapResults.PrivacyEnable : NamecheapResults.PrivacyDisable;
        return ChangeAsync(
            connection,
            command,
            NamecheapForms.Privacy(privacyId, enabled, forwardToEmail),
            result,
            NamecheapResults.Success,
            ct);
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
            NamecheapForms.Domain(domain),
            response => NamecheapContactReader.ReadRegistrant(response, NamecheapCommands.GetContacts),
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> SetContactAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapContactSet contacts,
        CancellationToken ct)
    {
        return ChangeAsync(
            connection,
            NamecheapCommands.SetContacts,
            NamecheapForms.Contact(domain, contacts),
            NamecheapResults.Contact,
            NamecheapResults.Success,
            ct);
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
            NamecheapForms.Split(domain),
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
        return ChangeAsync(
            connection,
            NamecheapCommands.DnsSetCustom,
            NamecheapForms.Nameservers(domain, nameservers),
            NamecheapResults.CustomNameserver,
            NamecheapResults.Updated,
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
            NamecheapForms.Split(domain),
            NamecheapResults.DefaultNameserver,
            NamecheapResults.Updated,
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
            NamecheapForms.Split(domain),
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
        return ChangeAsync(
            connection,
            NamecheapCommands.DnsSetHosts,
            NamecheapForms.Hosts(domain, zone),
            NamecheapResults.Hosts,
            NamecheapResults.Success,
            ct);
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
            NamecheapForms.Domain(domain),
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
        return ChangeAsync(
            connection,
            NamecheapCommands.DnsSetEmailForwarding,
            NamecheapForms.EmailForwards(domain, forwards),
            NamecheapResults.Forwarding,
            NamecheapResults.Success,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<IReadOnlyList<RegistrarTldPricing>>> GetPricingAsync(
        NamecheapConnection connection,
        CancellationToken ct)
    {
        return QueryAsync(
            connection,
            NamecheapCommands.GetPricing,
            NamecheapForms.Pricing(),
            response => NamecheapPricingReader.Read(response, NamecheapCommands.GetPricing),
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">Namecheap answered an error status.</exception>
    /// <exception cref="PluginHttpException">The request did not complete or ran past its deadline.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or does not say how many domains the account holds.
    /// </exception>
    public async Task<NamecheapReply<NamecheapAccountSummary>> GetAccountSummaryAsync(
        NamecheapConnection connection,
        CancellationToken ct)
    {
        var response = await _sender.SendAsync(connection, NamecheapCommands.GetList, NamecheapForms.Count(), ct);
        if (_answers.RefusalOf(response, NamecheapCommands.GetList) is { } failure)
        {
            return NamecheapReply<NamecheapAccountSummary>.Refused(failure);
        }

        var listing = NamecheapDomainReader.ReadList(response.CommandResponse, NamecheapCommands.GetList);
        var total = listing.TotalItems ?? throw new NamecheapUnexpectedReplyException(NamecheapCommands.GetList);
        return NamecheapReply<NamecheapAccountSummary>.Answered(new NamecheapAccountSummary(total));
    }

    /// <summary>Runs a command that answers a value.</summary>
    /// <typeparam name="T">The value.</typeparam>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="form">The parameters.</param>
    /// <param name="read">Reads the value out of the <c>CommandResponse</c> element.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="HttpRequestException">Namecheap answered an error status.</exception>
    /// <exception cref="PluginHttpException">The request did not complete or ran past its deadline.</exception>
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
        var response = await _sender.SendAsync(connection, command, form, ct);
        return _answers.RefusalOf(response, command) is { } failure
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
        var response = await _sender.SendAsync(connection, command, form, ct);
        if (_answers.RefusalOf(response, command) is { } failure)
        {
            return NamecheapReply.Refused(failure);
        }

        NamecheapAnswers.Confirmed(response, resultName, confirmAttribute, command);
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
        var response = await _sender.SendAsync(connection, command, form, ct);
        if (_answers.RefusalOf(response, command) is { } failure)
        {
            return NamecheapReply<NamecheapPurchase>.Refused(failure);
        }

        var result = NamecheapAnswers.Confirmed(response, resultName, confirmAttribute, command);
        return NamecheapReply<NamecheapPurchase>.Answered(new NamecheapPurchase(readExpiry(result)));
    }
}
