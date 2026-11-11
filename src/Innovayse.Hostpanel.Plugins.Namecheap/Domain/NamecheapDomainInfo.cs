using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>What Namecheap reports about one domain of the account.</summary>
/// <param name="Name">The domain name.</param>
/// <param name="CreatedAt">
/// When the domain was registered, or <see langword="null"/> when the answer gave no readable date.
/// </param>
/// <param name="ExpiresAt">
/// When the registration ends, or <see langword="null"/> when the answer gave no readable date.
/// </param>
/// <param name="Privacy">The state of the privacy subscription.</param>
/// <param name="PrivacyId">
/// The id of the privacy subscription, or <see langword="null"/> when the domain has none.
/// </param>
public sealed record NamecheapDomainInfo(
    string Name,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ExpiresAt,
    NamecheapPrivacy Privacy,
    string? PrivacyId);
