using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The operations about the account rather than one domain: the price list, the WHOIS record and the connection test.
/// </summary>
internal sealed class NamecheapAccountOperations
{
    /// <summary>The registrar name a WHOIS record of a domain in the account carries.</summary>
    private const string RegistrarName = "Namecheap";

    /// <summary>Namecheap's API.</summary>
    private readonly INamecheapApi _api;

    /// <summary>Structured logger; it receives the type of a failure and never its text.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NamecheapAccountOperations"/> class.</summary>
    /// <param name="api">Namecheap's API.</param>
    /// <param name="logger">Structured logger.</param>
    public NamecheapAccountOperations(INamecheapApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>Reads the price list for the top level domains Namecheap sells.</summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per top level domain, or a refusal.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        var connection = _api.Resolve(context.Connection);
        if (connection is null)
        {
            return NamecheapOutcomes.ValueNoAccess<IReadOnlyList<RegistrarTldPricing>>();
        }

        var reply = await _api.GetPricingAsync(connection, ct);
        return reply.Failure is { } failure
            ? NamecheapOutcomes.ValueFailure<IReadOnlyList<RegistrarTldPricing>>(failure)
            : ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Done(reply.Require());
    }

    /// <summary>Reads the funds of the account that an order can spend.</summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The balance, or the refusal.</returns>
    public async Task<ValueResult<RegistrarBalance, RegistrarRefusalReason>> GetBalanceAsync(
        RegistrarBalanceContext context,
        CancellationToken ct)
    {
        var connection = _api.Resolve(context.Connection);
        if (connection is null)
        {
            return NamecheapOutcomes.ValueNoAccess<RegistrarBalance>();
        }

        var reply = await _api.GetBalanceAsync(connection, ct);
        if (reply.Failure is { } failure)
        {
            return NamecheapOutcomes.ValueFailure<RegistrarBalance>(failure);
        }

        var balance = reply.Require();
        return ValueResult<RegistrarBalance, RegistrarRefusalReason>.Done(
            new RegistrarBalance(balance.Currency, balance.Available));
    }

    /// <summary>
    /// Reads the record of a domain the account holds. Namecheap's API has no lookup for other names, so a name the
    /// account does not hold is answered as not found.
    /// </summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, not found, or a refusal, including the refusal of the read of the registrant.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">Namecheap reported no creation or expiry date.</exception>
    public Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(
        RegistrarWhoisContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync<RegistrarWhois>(
            _api,
            context.Connection,
            context.DomainName,
            async (connection, domain) =>
            {
                var info = await _api.GetDomainInfoAsync(connection, domain, ct);
                if (info.Failure is { } failure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarWhois>(failure);
                }

                var state = info.Require();

                // A record without its dates is not a record: the host would show a made up date as if it were true.
                if (state.CreatedAt is not { } createdAt || state.ExpiresAt is not { } expiresAt)
                {
                    throw new NamecheapUnexpectedReplyException(nameof(IRegistrarWhoisPlugin.GetWhoisAsync));
                }

                // A registrant that cannot be read is the failure of that read, not a record with an empty owner.
                var contact = await _api.GetContactAsync(connection, domain, ct);
                if (contact.Failure is { } contactFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarWhois>(contactFailure);
                }

                var registrant = contact.Value is { } holder ? NameOf(holder) : string.Empty;
                return ValueResult<RegistrarWhois, RegistrarRefusalReason>.Done(
                    new RegistrarWhois(RegistrarName, registrant, createdAt, expiresAt));
            });
    }

    /// <summary>
    /// Tests the saved credentials with a call that changes nothing. A test never throws for a registrar that cannot be
    /// reached: that is the answer it exists to give.
    /// </summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome, with the number of domains when connected.</returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        var connection = _api.Resolve(context.Connection);
        if (connection is null)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        NamecheapReply<NamecheapAccountSummary> reply;
        try
        {
            reply = await _api.GetAccountSummaryAsync(connection, ct);
        }
        catch (Exception exception) when (IsUnreachable(exception, ct))
        {
            // Only the type is logged: the message of a failed request can name the address.
            _logger.LogWarning(
                "The Namecheap connection test could not reach Namecheap: {ErrorType}.",
                exception.GetType().Name);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }

        if (reply.Failure is { } failure)
        {
            _logger.LogWarning("Namecheap refused the connection test: {Failure}.", failure);
            return PanelConnectionTestResult.Failed(
                failure == NamecheapFailure.AccessDenied
                    ? PanelConnectionOutcome.AuthenticationFailed
                    : PanelConnectionOutcome.Unreachable);
        }

        return PanelConnectionTestResult.Connected(null, reply.Require().DomainCount);
    }

    /// <summary>
    /// Tells whether an exception means Namecheap could not be reached or did not answer as its API does.
    /// </summary>
    /// <param name="exception">The exception the call threw.</param>
    /// <param name="ct">The caller's token; a cancellation it asked for is not a failure of Namecheap.</param>
    /// <returns><see langword="true"/> for a failed request, an answer that is not the API, or a timeout.</returns>
    private static bool IsUnreachable(Exception exception, CancellationToken ct)
    {
        return exception is HttpRequestException or PluginHttpException or NamecheapUnexpectedReplyException
            || (exception is OperationCanceledException && !ct.IsCancellationRequested);
    }

    /// <summary>Names a registrant the way a WHOIS record shows one: the organization, otherwise the person.</summary>
    /// <param name="contact">The registrant contact.</param>
    /// <returns>The name.</returns>
    private static string NameOf(RegistrarContact contact)
    {
        return string.IsNullOrWhiteSpace(contact.Organization)
            ? (contact.FirstName + " " + contact.LastName).Trim()
            : contact.Organization.Trim();
    }
}
