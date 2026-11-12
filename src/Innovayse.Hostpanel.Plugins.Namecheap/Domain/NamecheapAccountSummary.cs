namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>What a successful call with the saved credentials shows about the account.</summary>
/// <param name="DomainCount">How many domains the account holds.</param>
public sealed record NamecheapAccountSummary(int DomainCount);
