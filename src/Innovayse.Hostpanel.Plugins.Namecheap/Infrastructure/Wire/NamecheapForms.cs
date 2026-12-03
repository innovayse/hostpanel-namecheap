using System.Globalization;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;

/// <summary>
/// The one place the parameters of each Namecheap command are spelled: which field carries which value, how a switch is
/// written and how the records of a list are numbered. The credentials are not here, the sender adds them last.
/// </summary>
internal static class NamecheapForms
{
    /// <summary>Starts the parameters of a command that addresses a domain by its whole name.</summary>
    /// <param name="domain">The name.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Domain(NamecheapDomainName domain)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.DomainName] = domain.Full,
        };
    }

    /// <summary>Starts the parameters of a command that addresses a domain by its two parts.</summary>
    /// <param name="domain">The name.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Split(NamecheapDomainName domain)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.Sld] = domain.Label,
            [NamecheapFields.Tld] = domain.Tld,
        };
    }

    /// <summary>Builds the parameters of the availability check of one name.</summary>
    /// <param name="domain">The name.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Check(NamecheapDomainName domain)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.DomainList] = domain.Full,
        };
    }

    /// <summary>Starts the parameters of a search in a paged list.</summary>
    /// <param name="searchTerm">The keyword, or <see langword="null"/> to list every entry.</param>
    /// <param name="page">The page, from one.</param>
    /// <param name="pageSize">The size of a page.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> List(string? searchTerm, int page, int pageSize)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.Page] = page.ToString(CultureInfo.InvariantCulture),
            [NamecheapFields.PageSize] = pageSize.ToString(CultureInfo.InvariantCulture),
        };
        if (!string.IsNullOrEmpty(searchTerm))
        {
            form[NamecheapFields.SearchTerm] = searchTerm;
        }

        return form;
    }

    /// <summary>Builds the parameters of a search in the list of transfers of one kind.</summary>
    /// <param name="domain">The name searched for.</param>
    /// <param name="page">The page, from one.</param>
    /// <param name="status">The kind of transfer.</param>
    /// <returns>The parameters.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not one the plugin asks for.</exception>
    public static Dictionary<string, string> TransferList(
        NamecheapDomainName domain,
        int page,
        NamecheapTransferStatus status)
    {
        var form = List(domain.Full, page, NamecheapPaging.ListPageSize);
        form[NamecheapFields.ListType] = ListTypeOf(status);
        return form;
    }

    /// <summary>Builds the parameters of the count of the domains of the account: one page of the least size.</summary>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Count()
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.Page] = NamecheapPaging.FirstPage.ToString(CultureInfo.InvariantCulture),
            [NamecheapFields.PageSize] = NamecheapPaging.CountPageSize.ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>Builds the parameters of a registration.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="years">The term.</param>
    /// <param name="whoisPrivacy">Whether the free privacy subscription is added and switched on.</param>
    /// <param name="nameservers">The nameservers, or an empty list for the defaults of Namecheap.</param>
    /// <param name="contacts">The contact of each role.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Register(
        NamecheapDomainName domain,
        int years,
        bool whoisPrivacy,
        IReadOnlyList<string> nameservers,
        NamecheapContactSet contacts)
    {
        var form = Domain(domain);
        form[NamecheapFields.Years] = years.ToString(CultureInfo.InvariantCulture);
        form[NamecheapFields.AddFreeWhoisguard] = YesNo(whoisPrivacy);
        form[NamecheapFields.WgEnabled] = YesNo(whoisPrivacy);
        if (nameservers.Count > 0)
        {
            form[NamecheapFields.Nameservers] = string.Join(NamecheapFields.NameserverSeparator, nameservers);
        }

        NamecheapContactForm.Add(form, contacts);
        return form;
    }

    /// <summary>Builds the parameters of an incoming transfer.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="eppCode">The authorization code. Secret.</param>
    /// <param name="whoisPrivacy">Whether the free privacy subscription is added and switched on.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Transfer(NamecheapDomainName domain, string eppCode, bool whoisPrivacy)
    {
        var form = Domain(domain);
        form[NamecheapFields.Years] = NamecheapLimits.TransferYears.ToString(CultureInfo.InvariantCulture);
        form[NamecheapFields.EppCode] = NamecheapEppCode.ToWire(eppCode);
        form[NamecheapFields.AddFreeWhoisguard] = YesNo(whoisPrivacy);
        form[NamecheapFields.WgEnable] = YesNo(whoisPrivacy);
        return form;
    }

    /// <summary>Builds the parameters of a renewal.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="years">The term.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Renew(NamecheapDomainName domain, int years)
    {
        var form = Domain(domain);
        form[NamecheapFields.Years] = years.ToString(CultureInfo.InvariantCulture);
        return form;
    }

    /// <summary>Builds the parameters of a change of the registrar lock.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="locked">The wanted state.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> RegistrarLock(NamecheapDomainName domain, bool locked)
    {
        var form = Domain(domain);
        form[NamecheapFields.LockAction] = locked ? NamecheapFields.Lock : NamecheapFields.Unlock;
        return form;
    }

    /// <summary>Builds the parameters of a switch of the privacy subscription.</summary>
    /// <param name="privacyId">The id of the subscription.</param>
    /// <param name="enabled">The wanted state.</param>
    /// <param name="forwardToEmail">The address Namecheap forwards mail to when privacy is switched on.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Privacy(string privacyId, bool enabled, string? forwardToEmail)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.WhoisguardId] = privacyId,
        };
        if (enabled)
        {
            form[NamecheapFields.ForwardedToEmail] = forwardToEmail ?? string.Empty;
        }

        return form;
    }

    /// <summary>Builds the parameters of a change of the contact.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="contacts">The contact of each role.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Contact(NamecheapDomainName domain, NamecheapContactSet contacts)
    {
        var form = Domain(domain);
        NamecheapContactForm.Add(form, contacts);
        return form;
    }

    /// <summary>Builds the parameters of a change to custom nameservers.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="nameservers">The complete list, in order.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Nameservers(NamecheapDomainName domain, IReadOnlyList<string> nameservers)
    {
        var form = Split(domain);
        form[NamecheapFields.Nameservers] = string.Join(NamecheapFields.NameserverSeparator, nameservers);
        return form;
    }

    /// <summary>Builds the parameters that write the host records of a zone as a whole.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="zone">The complete zone, with its mail mode.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Hosts(NamecheapDomainName domain, NamecheapDnsZone zone)
    {
        var form = Split(domain);
        if (zone.EmailType is { } mode)
        {
            form[NamecheapFields.EmailType] = mode;
        }

        for (var index = 0; index < zone.Hosts.Count; index++)
        {
            var host = zone.Hosts[index];
            form[Numbered(NamecheapFields.HostNamePrefix, index)] = host.Name;
            form[Numbered(NamecheapFields.RecordTypePrefix, index)] = host.Type;
            form[Numbered(NamecheapFields.AddressPrefix, index)] = host.Address;
            form[Numbered(NamecheapFields.TtlPrefix, index)] = host.Ttl.ToString(CultureInfo.InvariantCulture);
            if (host.IsMx && host.MxPref is { } priority)
            {
                form[Numbered(NamecheapFields.MxPrefPrefix, index)] = priority.ToString(CultureInfo.InvariantCulture);
            }
        }

        return form;
    }

    /// <summary>Builds the parameters that write the e-mail forwards of a domain as a whole.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="forwards">The complete list.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> EmailForwards(
        NamecheapDomainName domain,
        IReadOnlyList<NamecheapEmailForward> forwards)
    {
        var form = Domain(domain);
        for (var index = 0; index < forwards.Count; index++)
        {
            form[Numbered(NamecheapFields.MailBoxPrefix, index)] = forwards[index].Mailbox;
            form[Numbered(NamecheapFields.ForwardToPrefix, index)] = forwards[index].ForwardTo;
        }

        return form;
    }

    /// <summary>Builds the parameters of the price list of the domain products.</summary>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Pricing()
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NamecheapFields.ProductType] = NamecheapFields.DomainProduct,
        };
    }

    /// <summary>Spells a switch the way Namecheap does.</summary>
    /// <param name="on">Whether the switch is on.</param>
    /// <returns><c>yes</c> or <c>no</c>.</returns>
    private static string YesNo(bool on)
    {
        return on ? NamecheapFields.Yes : NamecheapFields.No;
    }

    /// <summary>Names a numbered parameter: Namecheap numbers the records of a list from one.</summary>
    /// <param name="prefix">The name without its number.</param>
    /// <param name="index">The zero based position in the list.</param>
    /// <returns>The name with its number.</returns>
    private static string Numbered(string prefix, int index)
    {
        return prefix + (index + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Names the kind of transfer list that holds a kind of transfer.</summary>
    /// <param name="status">The kind of transfer.</param>
    /// <returns>The list type Namecheap filters its transfer list by.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not one the plugin asks for.</exception>
    private static string ListTypeOf(NamecheapTransferStatus status)
    {
        return status switch
        {
            NamecheapTransferStatus.InProgress => NamecheapFields.ListInProgress,
            NamecheapTransferStatus.Cancelled => NamecheapFields.ListCancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Not a kind of transfer list."),
        };
    }

    /// <summary>Spells the parameters of the command that recovers an expired domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> Reactivate(NamecheapDomainName domain)
    {
        return Domain(domain);
    }

    /// <summary>Spells the parameters of the commands that read or delete a child nameserver.</summary>
    /// <param name="domain">The domain the nameserver lives under.</param>
    /// <param name="hostName">The full name of the nameserver.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> ChildNameserver(NamecheapDomainName domain, string hostName)
    {
        var form = Split(domain);
        form[NamecheapFields.Nameserver] = hostName;
        return form;
    }

    /// <summary>Spells the parameters of the command that creates a child nameserver.</summary>
    /// <param name="domain">The domain the nameserver lives under.</param>
    /// <param name="hostName">The full name of the nameserver.</param>
    /// <param name="address">The address of the nameserver.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> ChildNameserverCreate(
        NamecheapDomainName domain,
        string hostName,
        string address)
    {
        var form = ChildNameserver(domain, hostName);
        form[NamecheapFields.Ip] = address;
        return form;
    }

    /// <summary>Spells the parameters of the command that changes the address of a child nameserver.</summary>
    /// <param name="domain">The domain the nameserver lives under.</param>
    /// <param name="hostName">The full name of the nameserver.</param>
    /// <param name="oldAddress">The address the nameserver has now.</param>
    /// <param name="address">The address it should have.</param>
    /// <returns>The parameters.</returns>
    public static Dictionary<string, string> ChildNameserverUpdate(
        NamecheapDomainName domain,
        string hostName,
        string oldAddress,
        string address)
    {
        var form = ChildNameserverCreate(domain, hostName, address);
        form[NamecheapFields.OldIp] = oldAddress;
        return form;
    }
}
