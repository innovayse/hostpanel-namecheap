using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The DNS operations of a domain on Namecheap's own nameservers. Namecheap replaces the whole zone on every write, so
/// a change reads the zone, changes the list in memory and writes the list back. A record the SDK has no type for stays
/// in the list untouched. When the zone cannot be read nothing is written. A zone keeps mail exchanger records only in
/// the mail mode <c>MX</c>, so a write that adds one carries that mode and any other write carries the mode it read.
/// </summary>
internal sealed class NamecheapDnsOperations
{
    /// <summary>Namecheap's API.</summary>
    private readonly INamecheapApi _api;

    /// <summary>Initializes a new instance of the <see cref="NamecheapDnsOperations"/> class.</summary>
    /// <param name="api">Namecheap's API.</param>
    public NamecheapDnsOperations(INamecheapApi api)
    {
        _api = api;
    }

    /// <summary>Reads every record of the zone that the SDK can describe.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, not found, or a refusal.</returns>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return NamecheapTargets.ValueAsync<IReadOnlyList<RegistrarDnsRecord>>(
            _api,
            context.Connection,
            context.Domain.Name,
            async (connection, domain) =>
            {
                var reply = await _api.GetHostsAsync(connection, domain, ct);
                if (reply.Failure is { } failure)
                {
                    return NamecheapOutcomes.ValueFailure<IReadOnlyList<RegistrarDnsRecord>>(failure);
                }

                var zone = reply.Require();
                if (!zone.IsUsingOurDns)
                {
                    return NamecheapOutcomes.ValueRefused<IReadOnlyList<RegistrarDnsRecord>>(
                        RegistrarRefusalReason.Other);
                }

                IReadOnlyList<RegistrarDnsRecord> records = zone.Hosts
                    .Select(host => host.ToRecord())
                    .OfType<RegistrarDnsRecord>()
                    .ToList();
                return ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Done(records);
            });
    }

    /// <summary>Adds a record unless the zone already has it.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        var host = NamecheapDnsHost.TryFrom(context.Record);
        if (host is null)
        {
            return Task.FromResult(NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.DnsRecordInvalid));
        }

        return ModifyAsync(
            context.Connection,
            context.Domain,
            host.IsMx,
            hosts =>
            {
                if (hosts.Any(existing => existing.Matches(context.Record)))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                hosts.Add(host);
                return null;
            },
            ct);
    }

    /// <summary>Changes a record, found by its type, host and value or by its id.</summary>
    /// <param name="context">The account, the domain, the record as it is and the content it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        var updated = NamecheapDnsHost.TryFrom(context.Updated);
        if (updated is null)
        {
            return Task.FromResult(NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.DnsRecordInvalid));
        }

        return ModifyAsync(
            context.Connection,
            context.Domain,
            updated.IsMx,
            hosts =>
            {
                var index = hosts.FindIndex(host => host.Matches(context.Current));
                if (index < 0)
                {
                    // The record is gone from where the host last saw it: a record with the new content is the earlier
                    // attempt.
                    return hosts.Any(host => host.HasContentOf(context.Updated))
                        ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                        : OperationResult<RegistrarRefusalReason>.NotFound();
                }

                if (hosts[index].HasContentOf(context.Updated))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                hosts[index] = updated;
                return null;
            },
            ct);
    }

    /// <summary>Removes a record. A record that is already gone is a success.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        return ModifyAsync(
            context.Connection,
            context.Domain,
            false,
            hosts => hosts.RemoveAll(host => host.Matches(context.Record)) == 0
                ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                : null,
            ct);
    }

    /// <summary>
    /// Switches DNS hosting of a domain. Switching on delegates the domain to Namecheap's nameservers. Namecheap has no
    /// call that switches hosting off; the nameservers are changed with the nameserver operation instead.
    /// </summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetDnsManagementAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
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

                if (current.IsOurDns == context.Enabled)
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                return context.Enabled
                    ? NamecheapOutcomes.ActionResult(await _api.UseDefaultNameserversAsync(connection, domain, ct))
                    : OperationResult<RegistrarRefusalReason>.NotSupported();
            });
    }

    /// <summary>
    /// Reads the zone, lets a change edit the list, and writes the list back when the change asks for it.
    /// </summary>
    /// <param name="connection">The account as the host saved it.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="addsMx">Whether the change puts a mail exchanger record in the zone.</param>
    /// <param name="change">
    /// Edits the list in place; answers a result when nothing needs to be written, otherwise <see langword="null"/>.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private Task<OperationResult<RegistrarRefusalReason>> ModifyAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        bool addsMx,
        Func<List<NamecheapDnsHost>, OperationResult<RegistrarRefusalReason>?> change,
        CancellationToken ct)
    {
        return NamecheapTargets.ActionAsync(
            _api,
            connection,
            domain.Name,
            async (credentials, name) =>
            {
                var current = await _api.GetHostsAsync(credentials, name, ct);
                if (current.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                var zone = current.Require();
                if (!zone.IsUsingOurDns)
                {
                    return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.Other);
                }

                var hosts = zone.Hosts.ToList();
                var settled = change(hosts);
                if (settled is not null)
                {
                    return settled;
                }

                return NamecheapOutcomes.ActionResult(
                    await _api.SetHostsAsync(credentials, name, zone.Edited(hosts, addsMx), ct));
            });
    }
}
