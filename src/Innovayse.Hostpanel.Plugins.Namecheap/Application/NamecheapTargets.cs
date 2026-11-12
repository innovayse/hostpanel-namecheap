using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The one place the account and the domain of an operation are checked before anything is sent. An account that cannot
/// be used is refused as access denied, and a name that is not a domain is answered as the operation decides: a domain
/// the account does not hold unless it says otherwise.
/// </summary>
internal static class NamecheapTargets
{
    /// <summary>Runs a change on a domain once the account and the name are usable.</summary>
    /// <param name="api">Namecheap's API, which resolves the account.</param>
    /// <param name="connection">The account as the host saved it.</param>
    /// <param name="domainName">The name as the host stores it.</param>
    /// <param name="run">The change.</param>
    /// <returns>The answer of the change, access denied or not found.</returns>
    public static Task<OperationResult<RegistrarRefusalReason>> ActionAsync(
        INamecheapApi api,
        RegistrarConnection connection,
        string domainName,
        Func<NamecheapConnection, NamecheapDomainName, Task<OperationResult<RegistrarRefusalReason>>> run)
    {
        var credentials = api.Resolve(connection);
        if (credentials is null)
        {
            return Task.FromResult(NamecheapOutcomes.ActionNoAccess());
        }

        var domain = NamecheapDomainName.TrySplit(domainName);
        if (domain is null)
        {
            return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotFound());
        }

        return run(credentials, domain);
    }

    /// <summary>Runs a read on a domain once the account and the name are usable.</summary>
    /// <typeparam name="T">The value the read answers.</typeparam>
    /// <param name="api">Namecheap's API, which resolves the account.</param>
    /// <param name="connection">The account as the host saved it.</param>
    /// <param name="domainName">The name as the host stores it.</param>
    /// <param name="run">The read.</param>
    /// <returns>The answer of the read, access denied or not found.</returns>
    public static Task<ValueResult<T, RegistrarRefusalReason>> ValueAsync<T>(
        INamecheapApi api,
        RegistrarConnection connection,
        string domainName,
        Func<NamecheapConnection, NamecheapDomainName, Task<ValueResult<T, RegistrarRefusalReason>>> run)
        where T : class
    {
        return ValueAsync<T>(api, connection, domainName, ValueResult<T, RegistrarRefusalReason>.NotFound, run);
    }

    /// <summary>
    /// Runs an operation on a domain once the account and the name are usable, with its own answer for a name that is
    /// not a domain.
    /// </summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <param name="api">Namecheap's API, which resolves the account.</param>
    /// <param name="connection">The account as the host saved it.</param>
    /// <param name="domainName">The name as the host stores it.</param>
    /// <param name="whenNotAName">The answer for a name that is not a domain.</param>
    /// <param name="run">The operation.</param>
    /// <returns>The answer of the operation, access denied, or the answer for a name that is not a domain.</returns>
    public static Task<ValueResult<T, RegistrarRefusalReason>> ValueAsync<T>(
        INamecheapApi api,
        RegistrarConnection connection,
        string domainName,
        Func<ValueResult<T, RegistrarRefusalReason>> whenNotAName,
        Func<NamecheapConnection, NamecheapDomainName, Task<ValueResult<T, RegistrarRefusalReason>>> run)
        where T : class
    {
        var credentials = api.Resolve(connection);
        if (credentials is null)
        {
            return Task.FromResult(NamecheapOutcomes.ValueNoAccess<T>());
        }

        var domain = NamecheapDomainName.TrySplit(domainName);
        if (domain is null)
        {
            return Task.FromResult(whenNotAName());
        }

        return run(credentials, domain);
    }

    /// <summary>Gets the reference to keep for a domain: the one the host sent, otherwise the name.</summary>
    /// <param name="domain">The domain as the host addresses it.</param>
    /// <param name="name">The split name.</param>
    /// <returns>A reference that is not empty.</returns>
    public static string ReferenceOf(RegistrarDomain domain, NamecheapDomainName name)
    {
        return string.IsNullOrWhiteSpace(domain.RegistrarRef) ? name.Full : domain.RegistrarRef;
    }
}
