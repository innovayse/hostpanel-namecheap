namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>One domain as the account's domain list shows it.</summary>
/// <param name="Name">The domain name.</param>
/// <param name="ExpiresAt">
/// When the registration ends, or <see langword="null"/> when the list gave no readable date.
/// </param>
/// <param name="IsLocked">Whether the registrar lock is on.</param>
/// <param name="IsOurDns">Whether the domain uses Namecheap's own nameservers.</param>
/// <param name="IsExpired">
/// Whether the registration has run out and the domain is in its grace or redemption period, which a restore recovers.
/// </param>
public sealed record NamecheapDomainSummary(
    string Name,
    DateTimeOffset? ExpiresAt,
    bool IsLocked,
    bool IsOurDns,
    bool IsExpired = false);
