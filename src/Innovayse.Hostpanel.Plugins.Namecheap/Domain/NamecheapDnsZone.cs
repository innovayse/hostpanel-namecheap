namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// The host records of a zone with its mail mode. Namecheap keeps a mail exchanger record only while the mode is
/// <c>MX</c> and drops it without an error otherwise, so a write has to carry the mode along with the records.
/// </summary>
/// <param name="IsUsingOurDns">Whether the domain uses Namecheap's own nameservers, which the zone needs.</param>
/// <param name="EmailType">
/// The mail mode Namecheap reported, or <see langword="null"/> when the answer gave none.
/// </param>
/// <param name="Hosts">The records, in the order Namecheap lists them.</param>
public sealed record NamecheapDnsZone(bool IsUsingOurDns, string? EmailType, IReadOnlyList<NamecheapDnsHost> Hosts)
{
    /// <summary>The mail mode under which Namecheap keeps mail exchanger records.</summary>
    public const string MxMode = "MX";

    /// <summary>Builds the zone to write after an edit.</summary>
    /// <param name="hosts">The records the zone holds after the edit.</param>
    /// <param name="addsMx">
    /// Whether the edit puts a mail exchanger record in the zone. Records that were only read back never count, so an
    /// edit of another record cannot move a zone off a mail mode it was set to.
    /// </param>
    /// <returns>
    /// The zone with the records, in the mode <c>MX</c> when the edit adds a mail exchanger record, otherwise in the
    /// mode it was read in.
    /// </returns>
    public NamecheapDnsZone Edited(IReadOnlyList<NamecheapDnsHost> hosts, bool addsMx)
    {
        return this with { Hosts = hosts, EmailType = addsMx ? MxMode : EmailType };
    }
}
