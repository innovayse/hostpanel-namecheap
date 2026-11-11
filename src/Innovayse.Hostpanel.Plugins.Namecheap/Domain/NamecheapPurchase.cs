namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>A purchase Namecheap confirmed: the answer only exists when the confirming attribute said so.</summary>
/// <param name="ExpiresAt">
/// When the registration now ends, or <see langword="null"/> when the answer does not say.
/// </param>
public sealed record NamecheapPurchase(DateTimeOffset? ExpiresAt);
