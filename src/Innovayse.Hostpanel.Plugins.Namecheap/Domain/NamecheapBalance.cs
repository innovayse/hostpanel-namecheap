namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>The funds of the Namecheap account that an order can spend.</summary>
/// <param name="Currency">The ISO code of the currency of the account.</param>
/// <param name="Available">The amount that is free to spend.</param>
public sealed record NamecheapBalance(string Currency, decimal Available);
