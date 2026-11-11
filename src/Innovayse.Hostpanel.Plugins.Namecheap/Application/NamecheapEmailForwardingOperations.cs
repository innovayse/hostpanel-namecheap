using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The e-mail forwarding operations. Namecheap has no switch for forwarding: it is on whenever rules exist, and it
/// works only for a domain on Namecheap's own nameservers. Like the zone, the rules are replaced as a whole, so a
/// change reads the rules, edits the list in memory and writes it back.
/// </summary>
internal sealed class NamecheapEmailForwardingOperations
{
    /// <summary>Namecheap's API.</summary>
    private readonly INamecheapApi _api;

    /// <summary>Initializes a new instance of the <see cref="NamecheapEmailForwardingOperations"/> class.</summary>
    /// <param name="api">Namecheap's API.</param>
    public NamecheapEmailForwardingOperations(INamecheapApi api)
    {
        _api = api;
    }

    /// <summary>
    /// Switches forwarding. Switching off removes every rule. Switching on needs no call, so it is answered from what
    /// the account shows: forwarding is available when the domain uses Namecheap's nameservers, and refused otherwise.
    /// </summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetEmailForwardingAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        if (!context.Enabled)
        {
            return ModifyAsync(
                context.Connection,
                context.Domain,
                rules =>
                {
                    if (rules.Count == 0)
                    {
                        return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                    }

                    rules.Clear();
                    return null;
                },
                ct);
        }

        return NamecheapTargets.ActionAsync(
            _api,
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                var listed = await _api.FindDomainAsync(connection, domain, ct);
                if (listed.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                if (listed.Value is not { } current)
                {
                    return OperationResult<RegistrarRefusalReason>.NotFound();
                }

                return current.IsOurDns
                    ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                    : NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.Other);
            });
    }

    /// <summary>Adds a rule. A rule for the same mailbox is replaced, as the host's own provider did.</summary>
    /// <param name="context">The account, the domain and the rule.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> AddEmailForwardingRuleAsync(
        RegistrarEmailForwardingRuleContext context,
        CancellationToken ct)
    {
        return ModifyAsync(
            context.Connection,
            context.Domain,
            rules =>
            {
                var index = rules.FindIndex(rule => rule.IsFor(context.Rule.Source));
                if (index >= 0 && rules[index].SendsTo(context.Rule.Destination))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                var destination = context.Rule.Destination.Trim();
                if (index >= 0)
                {
                    // The mailbox keeps the spelling Namecheap already has; only its destination changes.
                    rules[index] = rules[index] with { ForwardTo = destination };
                }
                else
                {
                    var mailbox = NamecheapEmailForward.MailboxOf(context.Rule.Source);
                    rules.Add(new NamecheapEmailForward(mailbox, destination));
                }

                return null;
            },
            ct);
    }

    /// <summary>Changes the destination of the rule of a mailbox.</summary>
    /// <param name="context">The account, the domain and the rule with its new destination.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome; not found when the domain has no rule for the mailbox.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateEmailForwardingRuleAsync(
        RegistrarEmailForwardingRuleContext context,
        CancellationToken ct)
    {
        return ModifyAsync(
            context.Connection,
            context.Domain,
            rules =>
            {
                var index = rules.FindIndex(rule => rule.IsFor(context.Rule.Source));
                if (index < 0)
                {
                    return OperationResult<RegistrarRefusalReason>.NotFound();
                }

                if (rules[index].SendsTo(context.Rule.Destination))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                rules[index] = new NamecheapEmailForward(rules[index].Mailbox, context.Rule.Destination.Trim());
                return null;
            },
            ct);
    }

    /// <summary>Removes the rule of a mailbox. A rule that is already gone is a success.</summary>
    /// <param name="context">The account, the domain and the source of the rule.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteEmailForwardingRuleAsync(
        RegistrarEmailForwardingRemovalContext context,
        CancellationToken ct)
    {
        return ModifyAsync(
            context.Connection,
            context.Domain,
            rules => rules.RemoveAll(rule => rule.IsFor(context.Source)) == 0
                ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                : null,
            ct);
    }

    /// <summary>
    /// Reads the rules, lets a change edit the list, and writes the list back when the change asks for it. The domain
    /// is looked up first: forwarding works only on Namecheap's own nameservers, and the account list says so, where
    /// the answer to the rules does not.
    /// </summary>
    /// <param name="connection">The account as the host saved it.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="change">
    /// Edits the list in place; answers a result when nothing needs to be written, otherwise <see langword="null"/>.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private Task<OperationResult<RegistrarRefusalReason>> ModifyAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        Func<List<NamecheapEmailForward>, OperationResult<RegistrarRefusalReason>?> change,
        CancellationToken ct)
    {
        return NamecheapTargets.ActionAsync(
            _api,
            connection,
            domain.Name,
            async (credentials, name) =>
            {
                var listed = await _api.FindDomainAsync(credentials, name, ct);
                if (listed.Failure is { } listFailure)
                {
                    return NamecheapOutcomes.ActionFailure(listFailure);
                }

                if (listed.Value is not { } held)
                {
                    return OperationResult<RegistrarRefusalReason>.NotFound();
                }

                if (!held.IsOurDns)
                {
                    return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.Other);
                }

                var current = await _api.GetEmailForwardsAsync(credentials, name, ct);
                if (current.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                var rules = current.Require().ToList();
                var settled = change(rules);
                if (settled is not null)
                {
                    return settled;
                }

                return NamecheapOutcomes.ActionResult(await _api.SetEmailForwardsAsync(credentials, name, rules, ct));
            });
    }
}
