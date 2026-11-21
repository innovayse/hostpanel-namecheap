using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The operations that change the settings of a domain the account holds: the registrar lock, the privacy subscription,
/// the contact and the nameservers. Each one reads the current state first, so a repeat is answered as already applied
/// and a domain the account does not hold is answered as not found before anything is changed.
/// </summary>
internal sealed class NamecheapDomainSettingsOperations
{
    /// <summary>Namecheap's API.</summary>
    private readonly INamecheapApi _api;

    /// <summary>Initializes a new instance of the <see cref="NamecheapDomainSettingsOperations"/> class.</summary>
    /// <param name="api">Namecheap's API.</param>
    public NamecheapDomainSettingsOperations(INamecheapApi api)
    {
        _api = api;
    }

    /// <summary>Switches the registrar lock of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return SetLockAsync(context.Connection, context.Domain, context.Enabled, ct);
    }

    /// <summary>
    /// Prepares an outgoing transfer. Namecheap's API can unlock the domain but cannot reveal the authorization code,
    /// so the unlock is all that is done.
    /// </summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome of the unlock.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return SetLockAsync(context.Connection, context.Domain, false, ct);
    }

    /// <summary>Switches the privacy subscription of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ActionAsync(
            _api,
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                var info = await _api.GetDomainInfoAsync(connection, domain, ct);
                if (info.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                var state = info.Require();
                var alreadyThere = context.Enabled
                    ? state.Privacy == NamecheapPrivacy.Enabled
                    : state.Privacy != NamecheapPrivacy.Enabled;
                if (alreadyThere)
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                // Nothing to switch on without a subscription; the other states that get here have one.
                if (state.PrivacyId is not { } privacyId)
                {
                    return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.Other);
                }

                // Privacy mail is forwarded to the registrant, which Namecheap asks for only when switching on.
                string? forwardTo = null;
                if (context.Enabled)
                {
                    var registrant = await _api.GetContactAsync(connection, domain, ct);
                    if (registrant.Failure is { } contactFailure)
                    {
                        return NamecheapOutcomes.ActionFailure(contactFailure);
                    }

                    forwardTo = registrant.Value?.Email;
                    if (string.IsNullOrWhiteSpace(forwardTo))
                    {
                        return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.ContactInvalid);
                    }
                }

                return NamecheapOutcomes.ActionResult(
                    await _api.SetPrivacyAsync(connection, privacyId, context.Enabled, forwardTo, ct));
            });
    }

    /// <summary>Reads the registrant contact of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The contact, not found, or a refusal.</returns>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync<RegistrarContact>(
            _api,
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                var reply = await _api.GetContactAsync(connection, domain, ct);
                if (reply.Failure is { } failure)
                {
                    return NamecheapOutcomes.ValueFailure<RegistrarContact>(failure);
                }

                return reply.Value is { } contact
                    ? ValueResult<RegistrarContact, RegistrarRefusalReason>.Done(contact)
                    : ValueResult<RegistrarContact, RegistrarRefusalReason>.NotFound();
            });
    }

    /// <summary>Replaces the contact of a domain unless it already is the one sent.</summary>
    /// <param name="context">The account, the domain and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ActionAsync(
            _api,
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                if (!NamecheapExtendedAttributes.AreSendable(context.ExtendedAttributes))
                {
                    return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.Other);
                }

                var contacts = NamecheapContactSet.From(context.Contact, context.RoleContacts);
                if (!contacts.IsComplete())
                {
                    return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.ContactInvalid);
                }

                // A change of registrant can start a transfer lock at the registry, so an unchanged contact is not sent
                // again. Only the registrant can be read back, so a set whose other roles differ from it is always
                // sent.
                var current = await _api.GetContactAsync(connection, domain, ct);
                if (current.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                if (contacts.IsRegistrantOnly()
                    && current.Value is { } existing
                    && NamecheapContacts.AreSame(existing, context.Contact))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                return NamecheapOutcomes.ActionResult(await _api.SetContactAsync(connection, domain, contacts, ct));
            });
    }

    /// <summary>Replaces the nameservers of a domain unless it already has exactly that list.</summary>
    /// <param name="context">The account, the domain and the complete list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ActionAsync(
            _api,
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                var wanted = context.Nameservers.Select(server => server.Trim()).ToList();
                if (wanted.Count == 0 || wanted.Any(string.IsNullOrEmpty))
                {
                    return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.NameserverInvalid);
                }

                var current = await _api.GetNameserversAsync(connection, domain, ct);
                if (current.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                if (current.Require().SequenceEqual(wanted, StringComparer.OrdinalIgnoreCase))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                return NamecheapOutcomes.ActionResult(await _api.SetNameserversAsync(connection, domain, wanted, ct));
            });
    }

    /// <summary>Switches the registrar lock after reading the state it is in.</summary>
    /// <param name="connection">The account as the host saved it.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="locked">The wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private Task<OperationResult<RegistrarRefusalReason>> SetLockAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        bool locked,
        CancellationToken ct)
    {
        return NamecheapTargets.ActionAsync(
            _api,
            connection,
            domain.Name,
            async (credentials, name) =>
            {
                var listed = await _api.FindDomainAsync(credentials, name, ct);
                if (listed.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                if (listed.Value is not { } current)
                {
                    return OperationResult<RegistrarRefusalReason>.NotFound();
                }

                return current.IsLocked == locked
                    ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                    : NamecheapOutcomes.ActionResult(await _api.SetRegistrarLockAsync(credentials, name, locked, ct));
            });
    }
}
