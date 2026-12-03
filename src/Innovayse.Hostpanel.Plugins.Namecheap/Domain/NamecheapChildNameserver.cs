namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>A nameserver that lives under a domain of the account, as Namecheap holds it.</summary>
/// <param name="HostName">The full name of the nameserver.</param>
/// <param name="Addresses">The addresses it resolves to.</param>
public sealed record NamecheapChildNameserver(string HostName, IReadOnlyList<string> Addresses);
