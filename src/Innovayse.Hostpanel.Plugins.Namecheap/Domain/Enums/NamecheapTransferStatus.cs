namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

/// <summary>Where an incoming transfer stands, as Namecheap lists it.</summary>
public enum NamecheapTransferStatus
{
    /// <summary>Namecheap accepted the transfer and has not finished it.</summary>
    InProgress = 1,

    /// <summary>The transfer finished.</summary>
    Completed = 2,

    /// <summary>The transfer was cancelled or failed.</summary>
    Cancelled = 3,

    /// <summary>The list gave a status the plugin does not know.</summary>
    Other = 4,
}
