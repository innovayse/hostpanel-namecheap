using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The operations that sell a domain: availability, registration, incoming transfer, renewal and the check on an order
/// that was not finished. Each of them is safe to repeat. A repeat finds the earlier work by asking the account what it
/// holds, and a purchase is reported as done only when Namecheap confirmed it.
/// </summary>
internal sealed class NamecheapOrderOperations
{
    /// <summary>Namecheap's API.</summary>
    private readonly INamecheapApi _api;

    /// <summary>Structured logger; it never receives a secret, a contact detail or Namecheap's own sentence.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NamecheapOrderOperations"/> class.</summary>
    /// <param name="api">Namecheap's API.</param>
    /// <param name="logger">Structured logger.</param>
    public NamecheapOrderOperations(INamecheapApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>Checks whether a name can be registered now.</summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The availability, or a refusal.</returns>
    public async Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        var connection = NamecheapConnection.TryCreate(context.Connection);
        if (connection is null)
        {
            return NamecheapOutcomes.ValueNoAccess<RegistrarAvailability>();
        }

        var domain = NamecheapDomainName.TrySplit(context.DomainName);
        if (domain is null)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(new RegistrarAvailability(false));
        }

        var reply = await _api.CheckAvailabilityAsync(connection, domain, ct);
        return reply.Failure is { } failure
            ? NamecheapOutcomes.ValueFailure<RegistrarAvailability>(failure)
            : ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(reply.Require());
    }

    /// <summary>Registers a domain, or finds the registration an earlier attempt made.</summary>
    /// <param name="context">The account, the name, the period, the options and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        var connection = NamecheapConnection.TryCreate(context.Connection);
        if (connection is null)
        {
            return NamecheapOutcomes.ValueNoAccess<RegistrarOrder>();
        }

        var domain = NamecheapDomainName.TrySplit(context.DomainName);
        if (domain is null)
        {
            return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.DomainUnavailable);
        }

        if (!NamecheapLimits.IsValidYears(context.Years))
        {
            return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.Other);
        }

        if (!NamecheapContacts.IsComplete(context.Contact))
        {
            _logger.LogWarning("The registrant contact of an order is incomplete; nothing was ordered.");
            return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.ContactInvalid);
        }

        // A domain the account already holds is the earlier attempt: it is neither bought nor changed again.
        var held = await _api.FindDomainAsync(connection, domain, ct);
        if (held.Failure is { } lookupFailure)
        {
            return NamecheapOutcomes.ValueFailure<RegistrarOrder>(lookupFailure);
        }

        if (held.Value is { } existing)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                new RegistrarOrder(domain.Full, existing.ExpiresAt, false));
        }

        var created = await _api.RegisterDomainAsync(
            connection, domain, context.Years, context.WhoisPrivacy, context.Nameservers, context.Contact, ct);
        if (created.Failure is { } failure)
        {
            return await SettleRefusedRegistrationAsync(connection, domain, failure, ct);
        }

        var expiresAt = created.Require().ExpiresAt ?? await ReadExpiryAsync(connection, domain, ct);
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
            new RegistrarOrder(domain.Full, expiresAt, false));
    }

    /// <summary>Starts an incoming transfer, or finds the one an earlier attempt started.</summary>
    /// <param name="context">The account, the name and the authorization code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        var connection = NamecheapConnection.TryCreate(context.Connection);
        if (connection is null)
        {
            return NamecheapOutcomes.ValueNoAccess<RegistrarOrder>();
        }

        var domain = NamecheapDomainName.TrySplit(context.DomainName);
        if (domain is null)
        {
            return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.TransferNotAllowed);
        }

        if (string.IsNullOrWhiteSpace(context.EppCode))
        {
            return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.EppCodeInvalid);
        }

        // Namecheap is not known to refuse a second order for a name already in transfer, so the account is asked
        // first.
        var held = await _api.FindDomainAsync(connection, domain, ct);
        if (held.Failure is { } heldFailure)
        {
            return NamecheapOutcomes.ValueFailure<RegistrarOrder>(heldFailure);
        }

        if (held.Value is { } existing)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                new RegistrarOrder(domain.Full, existing.ExpiresAt, false));
        }

        var transfers = await _api.ListTransfersAsync(connection, domain, ct);
        if (transfers.Failure is { } listFailure)
        {
            return NamecheapOutcomes.ValueFailure<RegistrarOrder>(listFailure);
        }

        if (transfers.Require().Any(entry => entry.Status == NamecheapTransferStatus.InProgress))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                new RegistrarOrder(domain.Full, null, true));
        }

        var created = await _api.TransferDomainAsync(connection, domain, context.EppCode, context.WhoisPrivacy, ct);
        return created.Failure is { } failure
            ? NamecheapOutcomes.ValueFailure<RegistrarOrder>(failure)
            : ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(new RegistrarOrder(domain.Full, null, true));
    }

    /// <summary>
    /// Renews a domain. A renewal charges the account every time, so the expiry Namecheap reports is compared with the
    /// one the host held before the first call: a domain already at or past it plus the years is not renewed again.
    /// </summary>
    /// <param name="context">The account, the domain, the years and the expiry the host holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    /// <exception cref="InvalidOperationException">
    /// The host holds an expiry but Namecheap reports none, so a repeat cannot be told from a first call.
    /// </exception>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        return await NamecheapTargets.ValueAsync<RegistrarOrder>(
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                if (!NamecheapLimits.IsValidYears(context.Years))
                {
                    return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.Other);
                }

                var reference = NamecheapTargets.ReferenceOf(context.Domain, domain);
                var held = await _api.FindDomainAsync(connection, domain, ct);
                if (held.Failure is { } lookupFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(lookupFailure);
                }

                if (held.Value is not { } current)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
                }

                if (context.CurrentExpiresAt is { } before)
                {
                    if (current.ExpiresAt is not { } actual)
                    {
                        // Renewing blind could charge twice, and refusing would hide a renewal that happened: the host
                        // retries.
                        throw new InvalidOperationException(
                            "Namecheap reports no expiry, so a repeated renewal cannot be recognised.");
                    }

                    if (actual.UtcDateTime.Date >= before.UtcDateTime.AddYears(context.Years).Date)
                    {
                        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                            new RegistrarOrder(reference, actual, false));
                    }
                }

                var renewed = await _api.RenewDomainAsync(connection, domain, context.Years, ct);
                return renewed.Failure is { } failure
                    ? NamecheapOutcomes.ValueFailure<RegistrarOrder>(failure)
                    : ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                        new RegistrarOrder(reference, renewed.Require().ExpiresAt, false));
            });
    }

    /// <summary>Asks whether a registration or a transfer that was not finished is now active.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order: still polling while a transfer is in progress, otherwise with the expiry; not found, or a refusal for
    /// a cancelled transfer.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await NamecheapTargets.ValueAsync<RegistrarOrder>(
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                var reference = NamecheapTargets.ReferenceOf(context.Domain, domain);
                var info = await _api.GetDomainInfoAsync(connection, domain, ct);
                if (info.Failure is not { } infoFailure)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                        new RegistrarOrder(reference, info.Require().ExpiresAt, false));
                }

                if (infoFailure != NamecheapFailure.NotFound)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(infoFailure);
                }

                // The account does not hold the name: it may still be on its way in.
                var transfers = await _api.ListTransfersAsync(connection, domain, ct);
                if (transfers.Failure is { } listFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(listFailure);
                }

                var entries = transfers.Require();
                if (entries.Any(entry => entry.Status == NamecheapTransferStatus.InProgress))
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                        new RegistrarOrder(reference, null, true));
                }

                return entries.Any(entry => entry.Status == NamecheapTransferStatus.Cancelled)
                    ? NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.TransferNotAllowed)
                    : ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
            });
    }

    /// <summary>
    /// Settles a registration Namecheap refused. A purchase whose answer was lost may have gone through, and its retry
    /// is
    /// then refused as unavailable because the account holds the name; refusing that would refund a domain we own. So
    /// that
    /// one refusal is checked against the account first.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name that was ordered.</param>
    /// <param name="failure">Why Namecheap refused.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The earlier registration when the account holds the name, otherwise the refusal.</returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> SettleRefusedRegistrationAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        NamecheapFailure failure,
        CancellationToken ct)
    {
        if (failure == NamecheapFailure.DomainUnavailable)
        {
            var held = await _api.FindDomainAsync(connection, domain, ct);
            if (held.Value is { } existing)
            {
                _logger.LogWarning(
                    "Namecheap refused an order but the account already holds the name; counting it as placed.");
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                    new RegistrarOrder(domain.Full, existing.ExpiresAt, false));
            }
        }

        return NamecheapOutcomes.ValueFailure<RegistrarOrder>(failure);
    }

    /// <summary>Reads the expiry of a domain just bought, because the purchase answer does not carry one.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The expiry, or <see langword="null"/> when the list does not give one.</returns>
    private async Task<DateTimeOffset?> ReadExpiryAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        CancellationToken ct)
    {
        var listed = await _api.FindDomainAsync(connection, domain, ct);
        return listed.Value?.ExpiresAt;
    }
}
