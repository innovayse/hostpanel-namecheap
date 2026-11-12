using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>The rules about host records: what Namecheap can hold, and when two records are the same record.</summary>
public sealed class NamecheapDnsHostTests
{
    /// <summary>
    /// A record the SDK describes becomes a host record, and an SRV record, an empty value, a bad time to live or an MX
    /// without priority do not.
    /// </summary>
    [Fact]
    public void TryFrom_AcceptsWhatNamecheapCanHold()
    {
        var a = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 300, null);

        NamecheapDnsHost.TryFrom(a).Should().Be(new NamecheapDnsHost(null, "www", "A", "192.0.2.1", 300, null));
        NamecheapDnsHost.TryFrom(a with { Type = RegistrarDnsRecordType.Srv }).Should().BeNull();
        NamecheapDnsHost.TryFrom(a with { Value = " " }).Should().BeNull();
        NamecheapDnsHost.TryFrom(a with { Host = string.Empty }).Should().BeNull();
        NamecheapDnsHost.TryFrom(a with { Ttl = NamecheapDnsHost.MinTtl - 1 }).Should().BeNull();
        NamecheapDnsHost.TryFrom(a with { Ttl = NamecheapDnsHost.MaxTtl + 1 }).Should().BeNull();
        NamecheapDnsHost.TryFrom(a with { Type = RegistrarDnsRecordType.Mx }).Should().BeNull();
        NamecheapDnsHost.TryFrom(a with { Type = RegistrarDnsRecordType.Mx, Priority = 10 })!.IsMx.Should().BeTrue();
    }

    /// <summary>
    /// A record is matched by id, or by type, host and value; text records exactly, others ignoring case and a trailing
    /// dot.
    /// </summary>
    [Fact]
    public void Matches_FindsTheRecordByIdOrByContent()
    {
        var cname = new NamecheapDnsHost("7", "Blog", "CNAME", "Target.Example.Test.", 300, null);
        var txt = new NamecheapDnsHost("8", "@", "TXT", "v=spf1 -all", 300, null);

        cname.Matches(
            new RegistrarDnsRecord(
                null,
                RegistrarDnsRecordType.Cname,
                "blog",
                "target.example.test",
                60,
                null)).Should().BeTrue();
        cname.Matches(
            new RegistrarDnsRecord("7", RegistrarDnsRecordType.A, "other", "192.0.2.1", 60, null)).Should().BeTrue();
        cname.Matches(
            new RegistrarDnsRecord(
                null,
                RegistrarDnsRecordType.Cname,
                "blog",
                "else.example.test",
                60,
                null)).Should().BeFalse();
        txt.Matches(
            new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "V=SPF1 -ALL", 300, null)).Should().BeFalse();
        txt.Matches(
            new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "v=spf1 -all", 300, null)).Should().BeTrue();
    }

    /// <summary>Content includes the time to live and, for MX, the priority.</summary>
    [Fact]
    public void HasContentOf_ComparesTheTimeToLiveAndTheMxPriority()
    {
        var mx = new NamecheapDnsHost("1", "@", "MX", "mail.example.test", 300, 10);

        mx.HasContentOf(
            new RegistrarDnsRecord(
                null,
                RegistrarDnsRecordType.Mx,
                "@",
                "mail.example.test",
                300,
                10)).Should().BeTrue();
        mx.HasContentOf(
            new RegistrarDnsRecord(
                null,
                RegistrarDnsRecordType.Mx,
                "@",
                "mail.example.test",
                300,
                20)).Should().BeFalse();
        mx.HasContentOf(
            new RegistrarDnsRecord(
                null,
                RegistrarDnsRecordType.Mx,
                "@",
                "mail.example.test",
                600,
                10)).Should().BeFalse();
    }

    /// <summary>The priority counts for MX only: Namecheap sends one for every record.</summary>
    [Fact]
    public void ToRecord_KeepsThePriorityOnlyForMx()
    {
        new NamecheapDnsHost("1", "www", "A", "192.0.2.1", 300, 10).ToRecord()!.Priority.Should().BeNull();
        new NamecheapDnsHost("2", "@", "MX", "mail.example.test", 300, 10).ToRecord()!.Priority.Should().Be(10);
        new NamecheapDnsHost("3", "@", "CAA", "0 issue \"ca.example.test\"", 300, null).ToRecord().Should().BeNull();
    }

    /// <summary>A record type the SDK does not define is not guessed at: spelling it throws.</summary>
    [Fact]
    public void TryFrom_WithATypeTheSdkDoesNotDefine_Throws()
    {
        var unknown = new RegistrarDnsRecord(null, (RegistrarDnsRecordType)int.MaxValue, "www", "192.0.2.1", 300, null);

        var act = () => NamecheapDnsHost.TryFrom(unknown);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
