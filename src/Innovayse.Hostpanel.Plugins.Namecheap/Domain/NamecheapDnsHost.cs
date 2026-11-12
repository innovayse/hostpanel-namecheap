using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// One host record of a Namecheap zone. Namecheap replaces the whole zone on every write, so the plugin keeps the
/// record type as the text Namecheap sent: a record of a type the SDK has no value for (CAA, URL redirects) is written
/// back unchanged instead of being dropped.
/// </summary>
/// <param name="Id">
/// The id Namecheap gave the record, or <see langword="null"/> for a record that is not written yet.
/// </param>
/// <param name="Name">The host name relative to the zone, <c>@</c> for the zone itself.</param>
/// <param name="Type">The record type as Namecheap spells it.</param>
/// <param name="Address">The value of the record.</param>
/// <param name="Ttl">The time to live in seconds.</param>
/// <param name="MxPref">
/// The priority, or <see langword="null"/>. Namecheap sends one for every record; it counts for MX only.
/// </param>
public sealed record NamecheapDnsHost(string? Id, string Name, string Type, string Address, int Ttl, int? MxPref)
{
    /// <summary>The fewest seconds Namecheap accepts as a time to live.</summary>
    public const int MinTtl = 60;

    /// <summary>The most seconds Namecheap accepts as a time to live.</summary>
    public const int MaxTtl = 60000;

    /// <summary>The Namecheap spelling of an address record.</summary>
    private const string TypeA = "A";

    /// <summary>The Namecheap spelling of an IPv6 address record.</summary>
    private const string TypeAaaa = "AAAA";

    /// <summary>The Namecheap spelling of an alias record.</summary>
    private const string TypeCname = "CNAME";

    /// <summary>The Namecheap spelling of a mail exchanger record.</summary>
    private const string TypeMx = "MX";

    /// <summary>The Namecheap spelling of a text record.</summary>
    private const string TypeTxt = "TXT";

    /// <summary>The Namecheap spelling of a nameserver record.</summary>
    private const string TypeNs = "NS";

    /// <summary>The character that ends a fully qualified host name.</summary>
    private const char RootDot = '.';

    /// <summary>
    /// Gets a value indicating whether this is a mail exchanger record, the only type whose priority counts.
    /// </summary>
    public bool IsMx => string.Equals(Type, TypeMx, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Builds a host record from an SDK record.
    /// </summary>
    /// <param name="record">The record to write.</param>
    /// <returns>
    /// The host record, or <see langword="null"/> when Namecheap cannot hold it: a type it has no record for, an empty
    /// host or value, a time to live outside its range, or an MX record without a priority.
    /// </returns>
    public static NamecheapDnsHost? TryFrom(RegistrarDnsRecord record)
    {
        var type = TypeText(record.Type);
        if (type is null
            || string.IsNullOrWhiteSpace(record.Host)
            || string.IsNullOrWhiteSpace(record.Value)
            || record.Ttl is < MinTtl or > MaxTtl)
        {
            return null;
        }

        if (record.Type == RegistrarDnsRecordType.Mx && record.Priority is null)
        {
            return null;
        }

        return new NamecheapDnsHost(null, record.Host.Trim(), type, record.Value.Trim(), record.Ttl, record.Priority);
    }

    /// <summary>Converts the record to the SDK's value.</summary>
    /// <returns>The record, or <see langword="null"/> for a type the SDK has no value for.</returns>
    public RegistrarDnsRecord? ToRecord()
    {
        var type = ParseType(Type);
        if (type is null)
        {
            return null;
        }

        var priority = type == RegistrarDnsRecordType.Mx ? MxPref : null;
        return new RegistrarDnsRecord(Id, type.Value, Name, Address, Ttl, priority);
    }

    /// <summary>
    /// Tells whether this record is the one an SDK record names: by its id when it has one, otherwise by type, host and
    /// value.
    /// </summary>
    /// <param name="record">The record the host means.</param>
    /// <returns><see langword="true"/> when it is the same record.</returns>
    public bool Matches(RegistrarDnsRecord record)
    {
        if (record.Id is not null && string.Equals(Id, record.Id, StringComparison.Ordinal))
        {
            return true;
        }

        var type = TypeText(record.Type);
        return type is not null
            && string.Equals(Type, type, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Name, record.Host.Trim(), StringComparison.OrdinalIgnoreCase)
            && SameAddress(record.Value.Trim());
    }

    /// <summary>Tells whether this record already has the whole content of an SDK record.</summary>
    /// <param name="record">The content wanted.</param>
    /// <returns>
    /// <see langword="true"/> when type, host, value, time to live and, for MX, priority are the same.
    /// </returns>
    public bool HasContentOf(RegistrarDnsRecord record)
    {
        var type = TypeText(record.Type);
        return type is not null
            && string.Equals(Type, type, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Name, record.Host.Trim(), StringComparison.OrdinalIgnoreCase)
            && SameAddress(record.Value.Trim())
            && Ttl == record.Ttl
            && (record.Type != RegistrarDnsRecordType.Mx || MxPref == record.Priority);
    }

    /// <summary>Gets Namecheap's spelling of a record type.</summary>
    /// <param name="type">The SDK record type.</param>
    /// <returns>The spelling, or <see langword="null"/> for a type Namecheap has no record for (SRV).</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a record type of the SDK.</exception>
    private static string? TypeText(RegistrarDnsRecordType type)
    {
        return type switch
        {
            RegistrarDnsRecordType.A => TypeA,
            RegistrarDnsRecordType.Aaaa => TypeAaaa,
            RegistrarDnsRecordType.Cname => TypeCname,
            RegistrarDnsRecordType.Mx => TypeMx,
            RegistrarDnsRecordType.Txt => TypeTxt,
            RegistrarDnsRecordType.Ns => TypeNs,
            RegistrarDnsRecordType.Srv => null,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a record type of the SDK."),
        };
    }

    /// <summary>Reads Namecheap's spelling of a record type.</summary>
    /// <param name="text">The type as Namecheap sent it.</param>
    /// <returns>The SDK record type, or <see langword="null"/> for a type the SDK has no value for.</returns>
    private static RegistrarDnsRecordType? ParseType(string text)
    {
        return text.ToUpperInvariant() switch
        {
            TypeA => RegistrarDnsRecordType.A,
            TypeAaaa => RegistrarDnsRecordType.Aaaa,
            TypeCname => RegistrarDnsRecordType.Cname,
            TypeMx => RegistrarDnsRecordType.Mx,
            TypeTxt => RegistrarDnsRecordType.Txt,
            TypeNs => RegistrarDnsRecordType.Ns,
            _ => null,
        };
    }

    /// <summary>
    /// Compares the value of this record with another: a text record exactly, the others ignoring case and a trailing
    /// dot.
    /// </summary>
    /// <param name="other">The value to compare with.</param>
    /// <returns><see langword="true"/> when the values are the same.</returns>
    private bool SameAddress(string other)
    {
        if (string.Equals(Type, TypeTxt, StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(Address, other, StringComparison.Ordinal);
        }

        return string.Equals(Address.TrimEnd(RootDot), other.TrimEnd(RootDot), StringComparison.OrdinalIgnoreCase);
    }
}
