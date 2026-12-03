namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>
/// The result elements Namecheap answers a command with, and the attributes that confirm the work was done. An
/// <c>OK</c> envelope is not proof on its own: only the confirming attribute set to true says the command did its work.
/// </summary>
internal static class NamecheapResults
{
    /// <summary>The result element of a registration.</summary>
    public const string Register = "DomainCreateResult";

    /// <summary>The attribute that confirms a registration.</summary>
    public const string Registered = "Registered";

    /// <summary>The result element of an incoming transfer.</summary>
    public const string Transfer = "DomainTransferCreateResult";

    /// <summary>The attribute that confirms an incoming transfer.</summary>
    public const string Transferred = "Transfer";

    /// <summary>The result element of a renewal.</summary>
    public const string Renew = "DomainRenewResult";

    /// <summary>The attribute that confirms a renewal.</summary>
    public const string Renewed = "Renew";

    /// <summary>The attribute that confirms a change.</summary>
    public const string Success = "IsSuccess";

    /// <summary>The attribute that confirms a nameserver change.</summary>
    public const string Updated = "Updated";

    /// <summary>The result element of a registrar lock change.</summary>
    public const string Lock = "DomainSetRegistrarLockResult";

    /// <summary>The result element of a privacy switch on.</summary>
    public const string PrivacyEnable = "WhoisguardEnableResult";

    /// <summary>The result element of a privacy switch off.</summary>
    public const string PrivacyDisable = "WhoisguardDisableResult";

    /// <summary>The result element of a contact change.</summary>
    public const string Contact = "DomainSetContactResult";

    /// <summary>The result element of a custom nameserver change.</summary>
    public const string CustomNameserver = "DomainDNSSetCustomResult";

    /// <summary>The result element of a default nameserver change.</summary>
    public const string DefaultNameserver = "DomainDNSSetDefaultResult";

    /// <summary>The result element of a host record change.</summary>
    public const string Hosts = "DomainDNSSetHostsResult";

    /// <summary>The result element of an e-mail forwarding change.</summary>
    public const string Forwarding = "DomainEmailForwardingResult";

    /// <summary>The element that answers a reactivation.</summary>
    public const string Reactivate = "DomainReactivateResult";

    /// <summary>The element that answers the creation of a child nameserver.</summary>
    public const string NsCreate = "DomainNSCreateResult";

    /// <summary>The element that answers the deletion of a child nameserver.</summary>
    public const string NsDelete = "DomainNSDeleteResult";

    /// <summary>The element that answers the change of a child nameserver.</summary>
    public const string NsUpdate = "DomainNSUpdateResult";

    /// <summary>The element that answers the read of a child nameserver.</summary>
    public const string NsInfo = "DomainNSInfoResult";

    /// <summary>The element that answers the read of the balances.</summary>
    public const string Balances = "UserGetBalancesResult";
}
