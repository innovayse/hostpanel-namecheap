namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>The names of the Namecheap API commands the plugin sends.</summary>
internal static class NamecheapCommands
{
    /// <summary>Checks whether a name can be registered.</summary>
    public const string Check = "namecheap.domains.check";

    /// <summary>Lists the domains of the account.</summary>
    public const string GetList = "namecheap.domains.getList";

    /// <summary>Reads one domain of the account.</summary>
    public const string GetInfo = "namecheap.domains.getInfo";

    /// <summary>Registers a domain.</summary>
    public const string Create = "namecheap.domains.create";

    /// <summary>Starts an incoming transfer.</summary>
    public const string TransferCreate = "namecheap.domains.transfer.create";

    /// <summary>Lists the incoming transfers.</summary>
    public const string TransferGetList = "namecheap.domains.transfer.getList";

    /// <summary>Renews a domain.</summary>
    public const string Renew = "namecheap.domains.renew";

    /// <summary>Switches the registrar lock.</summary>
    public const string SetRegistrarLock = "namecheap.domains.setRegistrarLock";

    /// <summary>Reads the contacts of a domain.</summary>
    public const string GetContacts = "namecheap.domains.getContacts";

    /// <summary>Replaces the contacts of a domain.</summary>
    public const string SetContacts = "namecheap.domains.setContacts";

    /// <summary>Reads the nameservers of a domain.</summary>
    public const string DnsGetList = "namecheap.domains.dns.getList";

    /// <summary>Delegates a domain to custom nameservers.</summary>
    public const string DnsSetCustom = "namecheap.domains.dns.setCustom";

    /// <summary>Delegates a domain to Namecheap's nameservers.</summary>
    public const string DnsSetDefault = "namecheap.domains.dns.setDefault";

    /// <summary>Reads the host records of a zone.</summary>
    public const string DnsGetHosts = "namecheap.domains.dns.getHosts";

    /// <summary>Replaces the host records of a zone.</summary>
    public const string DnsSetHosts = "namecheap.domains.dns.setHosts";

    /// <summary>Reads the e-mail forwarding rules of a domain.</summary>
    public const string DnsGetEmailForwarding = "namecheap.domains.dns.getEmailForwarding";

    /// <summary>Replaces the e-mail forwarding rules of a domain.</summary>
    public const string DnsSetEmailForwarding = "namecheap.domains.dns.setEmailForwarding";

    /// <summary>Switches a privacy subscription on.</summary>
    public const string PrivacyEnable = "namecheap.whoisguard.enable";

    /// <summary>Switches a privacy subscription off.</summary>
    public const string PrivacyDisable = "namecheap.whoisguard.disable";

    /// <summary>Reads the price list.</summary>
    public const string GetPricing = "namecheap.users.getPricing";

    /// <summary>The command that recovers an expired domain from its redemption period.</summary>
    public const string Reactivate = "namecheap.domains.reactivate";

    /// <summary>The command that reads the balances of the account.</summary>
    public const string GetBalances = "namecheap.users.getBalances";

    /// <summary>The command that creates a child nameserver.</summary>
    public const string NsCreate = "namecheap.domains.ns.create";

    /// <summary>The command that deletes a child nameserver.</summary>
    public const string NsDelete = "namecheap.domains.ns.delete";

    /// <summary>The command that reads a child nameserver.</summary>
    public const string NsGetInfo = "namecheap.domains.ns.getInfo";

    /// <summary>The command that changes the address of a child nameserver.</summary>
    public const string NsUpdate = "namecheap.domains.ns.update";
}
