namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

/// <summary>
/// Which incoming transfers of Namecheap's transfer list are asked for. Namecheap filters the list by a type and
/// describes each entry only in free text, so the plugin asks for one kind at a time.
/// </summary>
public enum NamecheapTransferStatus
{
    /// <summary>Transfers Namecheap accepted and has not finished.</summary>
    InProgress = 1,

    /// <summary>Transfers that were cancelled or failed.</summary>
    Cancelled = 2,
}
