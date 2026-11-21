using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The list of the domains the account holds, read one page at a time for an import. The cursor the host sends back is
/// the number of the next page.
/// </summary>
internal sealed class NamecheapDomainListOperations
{
    /// <summary>The first page of the list; Namecheap counts pages from one.</summary>
    private const int FirstPage = 1;

    /// <summary>Namecheap's API.</summary>
    private readonly INamecheapApi _api;

    /// <summary>Initializes a new instance of the <see cref="NamecheapDomainListOperations"/> class.</summary>
    /// <param name="api">Namecheap's API.</param>
    public NamecheapDomainListOperations(INamecheapApi api)
    {
        _api = api;
    }

    /// <summary>Lists one page of the domains the account holds. A read, so a repeat is safe.</summary>
    /// <param name="context">The account and the cursor of the page wanted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or a refusal.</returns>
    public async Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        var connection = _api.Resolve(context.Connection);
        if (connection is null)
        {
            return NamecheapOutcomes.ValueNoAccess<RegistrarDomainPage>();
        }

        if (!TryReadPage(context.Cursor, out var page))
        {
            return NamecheapOutcomes.ValueRefused<RegistrarDomainPage>(RegistrarRefusalReason.Other);
        }

        var reply = await _api.ListDomainsPageAsync(connection, null, page, ct);
        if (reply.Failure is { } failure)
        {
            return NamecheapOutcomes.ValueFailure<RegistrarDomainPage>(failure);
        }

        var listing = reply.Require();
        var domains = listing.Items
            .Select(entry => new RegistrarListedDomain(new RegistrarDomain(entry.Name, entry.Name), entry.ExpiresAt))
            .ToList();
        var next = listing.IsLast ? null : (page + 1).ToString(CultureInfo.InvariantCulture);
        return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Done(new RegistrarDomainPage(domains, next));
    }

    /// <summary>Reads the page number out of a cursor.</summary>
    /// <param name="cursor">The cursor the host sent, or <see langword="null"/> for the first page.</param>
    /// <param name="page">The page number.</param>
    /// <returns><see langword="true"/> when the cursor is empty or a page number from one up.</returns>
    private static bool TryReadPage(string? cursor, out int page)
    {
        if (cursor is null)
        {
            page = FirstPage;
            return true;
        }

        return int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out page) && page >= FirstPage;
    }
}
