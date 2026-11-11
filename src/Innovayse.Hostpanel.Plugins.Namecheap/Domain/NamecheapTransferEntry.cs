using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>One incoming transfer as Namecheap lists it under a kind of transfer.</summary>
/// <param name="DomainName">The domain being transferred.</param>
/// <param name="Status">The kind of transfer the list was asked for, which is where Namecheap listed the entry.</param>
public sealed record NamecheapTransferEntry(string DomainName, NamecheapTransferStatus Status);
