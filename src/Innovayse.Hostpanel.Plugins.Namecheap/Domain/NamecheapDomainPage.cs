namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>One page of the domains the account lists.</summary>
/// <param name="Items">The domains of the page.</param>
/// <param name="IsLast">Whether no page follows this one.</param>
public sealed record NamecheapDomainPage(IReadOnlyList<NamecheapDomainSummary> Items, bool IsLast);
