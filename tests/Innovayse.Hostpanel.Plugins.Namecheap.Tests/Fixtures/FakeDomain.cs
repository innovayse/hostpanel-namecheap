using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>A domain held by the fake Namecheap account, with every setting the plugin reads or changes.</summary>
public sealed class FakeDomain
{
    /// <summary>Initializes a new instance of the <see cref="FakeDomain"/> class.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="id">The id Namecheap gives the domain.</param>
    /// <param name="expires">When the registration ends.</param>
    public FakeDomain(string name, int id, DateTime expires)
    {
        Name = name;
        Id = id;
        Expires = expires;
    }

    /// <summary>Gets the domain name.</summary>
    public string Name { get; }

    /// <summary>Gets the id Namecheap gives the domain.</summary>
    public int Id { get; }

    /// <summary>Gets or sets when the registration ends.</summary>
    public DateTime Expires { get; set; }

    /// <summary>Gets or sets a value indicating whether the registrar lock is on.</summary>
    public bool Locked { get; set; }

    /// <summary>Gets or sets a value indicating whether the domain uses the fake account's own nameservers.</summary>
    public bool OurDns { get; set; } = true;

    /// <summary>Gets the nameservers of the domain.</summary>
    public List<string> Nameservers { get; } = ["dns1.registrar-servers.test", "dns2.registrar-servers.test"];

    /// <summary>Gets the registrant fields by their Namecheap names, for example <c>FirstName</c>.</summary>
    public Dictionary<string, string> Registrant { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the id of the privacy subscription, or <see langword="null"/> when the domain has none.
    /// </summary>
    public string? PrivacyId { get; set; }

    /// <summary>Gets or sets a value indicating whether the privacy subscription is on.</summary>
    public bool PrivacyEnabled { get; set; }

    /// <summary>Gets or sets the mail mode of the zone, <c>NONE</c> for a new one.</summary>
    public string EmailType { get; set; } = "NONE";

    /// <summary>Gets the host records of the zone.</summary>
    public List<NamecheapDnsHost> Hosts { get; } = [];

    /// <summary>Gets the e-mail forwarding rules.</summary>
    public List<NamecheapEmailForward> Forwards { get; } = [];

    /// <summary>Gets or sets whether the registration has run out and the domain waits in its redemption period.</summary>
    public bool IsExpired { get; set; }

    /// <summary>Gets the child nameservers of the domain, by name, each with its one address.</summary>
    public Dictionary<string, string> ChildNameservers { get; } = new(StringComparer.OrdinalIgnoreCase);
}
