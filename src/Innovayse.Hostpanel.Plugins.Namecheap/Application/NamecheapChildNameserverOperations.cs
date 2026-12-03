using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The child nameservers of a domain. Every operation reads the state first, so a repeat ends in the same state and
/// answers a success.
/// </summary>
internal sealed class NamecheapChildNameserverOperations
{
    /// <summary>The port that resolves the account and finds the domain.</summary>
    private readonly INamecheapApi _api;

    /// <summary>The port to the child nameserver commands.</summary>
    private readonly INamecheapNameserverApi _servers;

    /// <summary>Initializes a new instance of the <see cref="NamecheapChildNameserverOperations"/> class.</summary>
    /// <param name="api">The port that resolves the account and finds the domain.</param>
    /// <param name="servers">The port to the child nameserver commands.</param>
    public NamecheapChildNameserverOperations(INamecheapApi api, INamecheapNameserverApi servers)
    {
        _api = api;
        _servers = servers;
    }

    /// <summary>Creates a nameserver under a domain; a nameserver that already has the address is a success.</summary>
    /// <param name="context">The account, the domain, the name and the address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> CreateAsync(
        RegistrarChildNameserverContext context,
        CancellationToken ct)
    {
        return RunAsync(
            context.Connection,
            context.Domain,
            context.HostName,
            context.IpAddresses,
            async (connection, domain, hostName, address) =>
            {
                var current = await _servers.GetAsync(connection, domain, hostName, ct);
                if (current.Failure is { } failure && failure != NamecheapFailure.NotFound)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                if (current.Value is { } existing)
                {
                    // Namecheap does not create a nameserver over another address; the caller asks for an update.
                    return Holds(existing, address)
                        ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                        : NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.NameserverInvalid);
                }

                return NamecheapOutcomes.ActionResult(
                    await _servers.CreateAsync(connection, domain, hostName, address, ct));
            },
            ct);
    }

    /// <summary>Changes the address of a nameserver; a nameserver that has the address already is a success.</summary>
    /// <param name="context">The account, the domain, the name and the address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateAsync(
        RegistrarChildNameserverContext context,
        CancellationToken ct)
    {
        return RunAsync(
            context.Connection,
            context.Domain,
            context.HostName,
            context.IpAddresses,
            async (connection, domain, hostName, address) =>
            {
                var current = await _servers.GetAsync(connection, domain, hostName, ct);
                if (current.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                var existing = current.Require();
                if (Holds(existing, address))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                // Namecheap replaces one address with another, so it has to be told the one it holds now.
                var oldAddress = existing.Addresses.FirstOrDefault()
                    ?? throw new NamecheapUnexpectedReplyException("namecheap.domains.ns.getInfo");
                return NamecheapOutcomes.ActionResult(
                    await _servers.UpdateAsync(connection, domain, hostName, oldAddress, address, ct));
            },
            ct);
    }

    /// <summary>Deletes a nameserver; one that is already gone is a success.</summary>
    /// <param name="context">The account, the domain and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteAsync(
        RegistrarChildNameserverRemovalContext context,
        CancellationToken ct)
    {
        return RunAsync(
            context.Connection,
            context.Domain,
            context.HostName,
            null,
            async (connection, domain, hostName, _) =>
            {
                var current = await _servers.GetAsync(connection, domain, hostName, ct);
                if (current.Failure is { } failure)
                {
                    return failure == NamecheapFailure.NotFound
                        ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                        : NamecheapOutcomes.ActionFailure(failure);
                }

                return NamecheapOutcomes.ActionResult(await _servers.DeleteAsync(connection, domain, hostName, ct));
            },
            ct);
    }

    /// <summary>
    /// Checks the account, the domain, the name and the address, and finds the domain, before it runs an operation.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="hostName">The name of the nameserver as the caller wrote it.</param>
    /// <param name="addresses">The addresses the caller gave, or <see langword="null"/> when the operation takes none.</param>
    /// <param name="run">The operation, with the account, the domain, the checked name and the checked address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private Task<OperationResult<RegistrarRefusalReason>> RunAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        string hostName,
        IReadOnlyList<string>? addresses,
        Func<NamecheapConnection, NamecheapDomainName, string, string, Task<OperationResult<RegistrarRefusalReason>>> run,
        CancellationToken ct)
    {
        return NamecheapTargets.ActionAsync(
            _api,
            connection,
            domain.Name,
            async (credentials, name) =>
            {
                // A domain the account does not hold is not found, whatever the name asked for.
                var listed = await _api.FindDomainAsync(credentials, name, ct);
                if (listed.Failure is { } failure)
                {
                    return NamecheapOutcomes.ActionFailure(failure);
                }

                if (listed.Value is null)
                {
                    return OperationResult<RegistrarRefusalReason>.NotFound();
                }

                var host = hostName.Trim().TrimEnd('.').ToLowerInvariant();
                // Only a nameserver under the domain is a child nameserver.
                if (!host.EndsWith("." + name.Full.ToLowerInvariant(), StringComparison.Ordinal))
                {
                    return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.NameserverInvalid);
                }

                var address = string.Empty;
                if (addresses is not null)
                {
                    // Namecheap keeps one address for a nameserver.
                    if (addresses.Count != 1 || !IPAddress.TryParse(addresses[0].Trim(), out var parsed))
                    {
                        return NamecheapOutcomes.ActionRefused(RegistrarRefusalReason.NameserverInvalid);
                    }

                    address = parsed.ToString();
                }

                return await run(credentials, name, host, address);
            });
    }

    /// <summary>Tells whether a nameserver resolves to exactly one address.</summary>
    /// <param name="server">The nameserver Namecheap holds.</param>
    /// <param name="address">The address in its normal form.</param>
    /// <returns><see langword="true"/> when the nameserver has that address and no other.</returns>
    private static bool Holds(NamecheapChildNameserver server, string address)
    {
        return server.Addresses.Count == 1
            && IPAddress.TryParse(server.Addresses[0], out var held)
            && held.ToString() == address;
    }
}
