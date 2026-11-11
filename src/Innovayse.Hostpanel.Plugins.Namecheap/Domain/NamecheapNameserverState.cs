namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>The nameservers a domain delegates to.</summary>
/// <param name="IsOurDns">Whether they are Namecheap's own.</param>
/// <param name="Nameservers">The nameserver host names, in the order Namecheap lists them.</param>
public sealed record NamecheapNameserverState(bool IsOurDns, IReadOnlyList<string> Nameservers);
