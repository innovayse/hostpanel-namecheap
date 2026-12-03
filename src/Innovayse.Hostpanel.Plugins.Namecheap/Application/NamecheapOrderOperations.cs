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
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync(
            _api,
            context.Connection,
            context.DomainName,
            () => ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(new RegistrarAvailability(false)),
            async (connection, domain) =>
            {
                var reply = await _api.CheckAvailabilityAsync(connection, domain, ct);
                return reply.Failure is { } failure
                    ? NamecheapOutcomes.ValueFailure<RegistrarAvailability>(failure)
                    : ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(reply.Require());
            });
    }

    /// <summary>Registers a domain, or finds the registration an earlier attempt made.</summary>
    /// <param name="context">The account, the name, the period, the options and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync(
            _api,
            context.Connection,
            context.DomainName,
            () => NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.DomainUnavailable),
            async (connection, domain) =>
            {
                if (!NamecheapLimits.IsValidYears(context.Years))
                {
                    return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.Other);
                }

                if (!NamecheapExtendedAttributes.AreSendable(context.ExtendedAttributes))
                {
                    _logger.LogWarning(
                        "The order carries registry attributes the plugin cannot send; nothing was ordered.");
                    return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.Other);
                }

                var contacts = NamecheapContactSet.From(context.Contact, context.RoleContacts);
                if (!contacts.IsComplete())
                {
                    _logger.LogWarning("A contact of an order is incomplete; nothing was ordered.");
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

                // The SDK carries no acknowledgement of a premium price on a registration, so a premium name is never
                // ordered: Namecheap would refuse the order without its premium parameters anyway.
                var offer = await _api.CheckAvailabilityAsync(connection, domain, ct);
                if (offer.Failure is { } offerFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(offerFailure);
                }

                if (offer.Require().Reason == RegistrarAvailabilityReason.Premium)
                {
                    _logger.LogWarning("The name is a premium name and cannot be ordered without its price agreed.");
                    return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.DomainUnavailable);
                }

                var created = await _api.RegisterDomainAsync(
                    connection,
                    domain,
                    context.Years,
                    context.WhoisPrivacy,
                    context.Nameservers,
                    contacts,
                    ct);
                if (created.Failure is { } failure)
                {
                    return await SettleRefusedRegistrationAsync(connection, domain, failure, ct);
                }

                var expiresAt = created.Require().ExpiresAt ?? await ReadExpiryAsync(connection, domain, ct);
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                    new RegistrarOrder(domain.Full, expiresAt, false));
            });
    }

    /// <summary>
    /// Starts an incoming transfer, or finds the one an earlier attempt started. Namecheap's transfer command takes no
    /// contact, so the contacts of the context are not sent; registry attributes cannot be sent either, so a transfer
    /// that carries them is refused.
    /// </summary>
    /// <param name="context">The account, the name and the authorization code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync(
            _api,
            context.Connection,
            context.DomainName,
            () => NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.TransferNotAllowed),
            async (connection, domain) =>
            {
                if (string.IsNullOrWhiteSpace(context.EppCode))
                {
                    return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.EppCodeInvalid);
                }

                if (!NamecheapExtendedAttributes.AreSendable(context.ExtendedAttributes))
                {
                    _logger.LogWarning(
                        "The transfer carries registry attributes the plugin cannot send; nothing was ordered.");
                    return NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.Other);
                }

                // Namecheap is not known to refuse a second order for a name already in transfer, so the account and
                // the transfers in progress are asked first.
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

                var pending = await _api.FindTransferAsync(connection, domain, NamecheapTransferStatus.InProgress, ct);
                if (pending.Failure is { } listFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(listFailure);
                }

                if (pending.Value is not null)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                        new RegistrarOrder(domain.Full, null, true));
                }

                var created = await _api.TransferDomainAsync(
                    connection,
                    domain,
                    context.EppCode,
                    context.WhoisPrivacy,
                    ct);
                return created.Failure is { } failure
                    ? NamecheapOutcomes.ValueFailure<RegistrarOrder>(failure)
                    : ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                        new RegistrarOrder(domain.Full, null, true));
            });
    }

    /// <summary>
    /// Renews a domain. A renewal charges the account every time, so the expiry Namecheap reports is compared with the
    /// one the host held before the first call: a domain already at or past it plus the years is not renewed again.
    /// </summary>
    /// <remarks>
    /// The SDK lets the host call without the expiry it held (<see cref="RegistrarRenewContext.CurrentExpiresAt"/> is
    /// <see langword="null"/>). There is then nothing to compare, so the domain is renewed at once, and a repeat of
    /// that call after an answer that was lost renews and charges again. Only a host that sends the expiry it held
    /// gets the protection against a repeated charge.
    /// </remarks>
    /// <param name="context">The account, the domain, the years and the expiry the host holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    /// <exception cref="InvalidOperationException">
    /// The host holds an expiry but Namecheap reports none, so a repeat cannot be told from a first call.
    /// </exception>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync<RegistrarOrder>(
            _api,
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

                // Without the expiry the host held there is no way to tell a repeat from a first call; the renewal is
                // sent and a repeat would charge again (see the remarks of this method).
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
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync<RegistrarOrder>(
            _api,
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
                var pending = await _api.FindTransferAsync(connection, domain, NamecheapTransferStatus.InProgress, ct);
                if (pending.Failure is { } pendingFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(pendingFailure);
                }

                if (pending.Value is not null)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                        new RegistrarOrder(reference, null, true));
                }

                var cancelled = await _api.FindTransferAsync(connection, domain, NamecheapTransferStatus.Cancelled, ct);
                if (cancelled.Failure is { } cancelledFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(cancelledFailure);
                }

                return cancelled.Value is not null
                    ? NamecheapOutcomes.ValueRefused<RegistrarOrder>(RegistrarRefusalReason.TransferNotAllowed)
                    : ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
            });
    }

    /// <summary>
    /// Recovers an expired domain from its grace or redemption period. A domain the account lists as active is the
    /// earlier attempt and is not charged again.
    /// </summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, already applied, refused or not found.</returns>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RestoreDomainAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync<RegistrarOrder>(
            _api,
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                var reference = NamecheapTargets.ReferenceOf(context.Domain, domain);
                var held = await _api.FindDomainAsync(connection, domain, ct);
                if (held.Failure is { } lookupFailure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(lookupFailure);
                }

                if (held.Value is { IsExpired: false } active)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                        new RegistrarOrder(reference, active.ExpiresAt, false));
                }

                var restored = await _api.ReactivateDomainAsync(connection, domain, ct);
                if (restored.Failure is { } failure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarOrder>(failure);
                }

                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                    new RegistrarOrder(reference, await ReadExpiryAsync(connection, domain, ct), false));
            });
    }

    /// <summary>
    /// Settles a registration Namecheap refused. A purchase whose answer was lost may have gone through, and its retry
    /// is then refused as unavailable because the account holds the name; refusing that would refund a domain we own.
    /// So that one refusal is checked against the account first.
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
