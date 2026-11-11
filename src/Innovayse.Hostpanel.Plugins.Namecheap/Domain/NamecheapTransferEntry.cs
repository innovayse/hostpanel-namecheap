using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>One incoming transfer as Namecheap lists it.</summary>
/// <param name="DomainName">The domain being transferred.</param>
/// <param name="Status">Where the transfer stands.</param>
public sealed record NamecheapTransferEntry(string DomainName, NamecheapTransferStatus Status);
