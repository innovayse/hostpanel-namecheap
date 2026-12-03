using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How the answers about domains are read: availability, the lists, one domain and a renewal.</summary>
public sealed class NamecheapDomainReaderTests
{
    /// <summary>The command named in the exceptions.</summary>
    private const string Command = "namecheap.domains.check";

    /// <summary>The name asked about.</summary>
    private const string Name = "example.com";

    /// <summary>Wraps result elements in the envelope element the readers receive.</summary>
    /// <param name="inner">The XML inside <c>CommandResponse</c>.</param>
    /// <returns>The <c>CommandResponse</c> element.</returns>
    private static XElement Response(string inner)
    {
        return XElement.Parse($"<CommandResponse>{inner}</CommandResponse>");
    }

    /// <summary>Builds the availability answer for the sample name.</summary>
    /// <param name="attributes">The attributes after the domain.</param>
    /// <returns>The <c>CommandResponse</c> element.</returns>
    private static XElement Check(string attributes)
    {
        return Response($"""<DomainCheckResult Domain="Example.com" {attributes}/>""");
    }

    /// <summary>A name is available only when Namecheap says so, it is not premium and the check had no error.</summary>
    /// <param name="attributes">The attributes of the result.</param>
    /// <param name="expected">The expected availability.</param>
    [Theory]
    [InlineData("""Available="true" """, true)]
    [InlineData("""Available="false" """, false)]
    [InlineData("""Available="true" IsPremiumName="true" """, false)]
    [InlineData("""Available="true" ErrorNo="0" """, true)]
    [InlineData("""Available="true" ErrorNo="2030166" """, false)]
    public void ReadAvailability_ReadsTheVerdict(string attributes, bool expected)
    {
        NamecheapDomainReader.ReadAvailability(Check(attributes), Name, Command).IsAvailable.Should().Be(expected);
    }

    /// <summary>A premium name with its price is available with the reason Premium and the quoted prices.</summary>
    [Fact]
    public void ReadAvailability_OfAPremiumNameWithAPrice_CarriesThePrice()
    {
        var result = NamecheapDomainReader.ReadAvailability(
            Check("""Available="true" IsPremiumName="true" PremiumRegistrationPrice="2500.0000" PremiumRenewalPrice="2400.00" """),
            Name,
            Command);

        result.IsAvailable.Should().BeTrue();
        result.Reason.Should().Be(RegistrarAvailabilityReason.Premium);
        result.PremiumPrice.Should().Be(new RegistrarPremiumPrice("USD", 2500m, 2400m));
    }

    /// <summary>The reason a name cannot be offered is read from the entry.</summary>
    /// <param name="attributes">The attributes of the result.</param>
    /// <param name="expected">The expected reason.</param>
    [Theory]
    [InlineData("""Available="false" """, RegistrarAvailabilityReason.Registered)]
    [InlineData("""Available="false" ErrorNo="2030280" """, RegistrarAvailabilityReason.TldNotSupported)]
    [InlineData("""Available="false" ErrorNo="2030166" """, RegistrarAvailabilityReason.Other)]
    [InlineData("""Available="true" IsPremiumName="true" """, RegistrarAvailabilityReason.Other)]
    public void ReadAvailability_GivesTheReason(string attributes, RegistrarAvailabilityReason expected)
    {
        NamecheapDomainReader.ReadAvailability(Check(attributes), Name, Command).Reason.Should().Be(expected);
    }

    /// <summary>The expired flag of a listed domain is read.</summary>
    [Fact]
    public void ReadList_ReadsTheExpiredFlag()
    {
        var response = Response(
            """<DomainGetListResult><Domain Name="a.com" IsExpired="true" /><Domain Name="b.com" IsExpired="false" /></DomainGetListResult>""");

        NamecheapDomainReader.ReadList(response, Command).Items.Select(entry => entry.IsExpired)
            .Should().Equal(true, false);
    }

    /// <summary>An answer with no result for the name, or a result that does not say, is not read as unavailable.</summary>
    [Fact]
    public void ReadAvailability_WithoutAVerdict_Throws()
    {
        var other = () => NamecheapDomainReader.ReadAvailability(
            Response("""<DomainCheckResult Domain="other.com" Available="true"/>"""),
            Name,
            Command);
        var silent = () => NamecheapDomainReader.ReadAvailability(Check(string.Empty), Name, Command);

        other.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
        silent.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A page of the domain list is read with the flags, the dates and the size of the whole list.</summary>
    [Fact]
    public void ReadList_ReadsTheDomainsAndTheSize()
    {
        var response = Response(
            """
            <DomainGetListResult>
              <Domain ID="1" Name="example.com" Expires="04/30/2027" IsLocked="true" IsOurDNS="false"/>
              <Domain ID="2" Name="" Expires="04/30/2027"/>
              <Domain ID="3" Name="other.net" IsLocked="false" IsOurDNS="true"/>
            </DomainGetListResult>
            <Paging><TotalItems>42</TotalItems></Paging>
            """);

        var page = NamecheapDomainReader.ReadList(response, "namecheap.domains.getList");

        page.TotalItems.Should().Be(42);
        page.Items.Select(item => item.Name).Should().Equal("example.com", "other.net");
        var first = page.Items[0];
        first.ExpiresAt.Should().Be(new DateTimeOffset(2027, 4, 30, 0, 0, 0, TimeSpan.Zero));
        first.IsLocked.Should().BeTrue();
        first.IsOurDns.Should().BeFalse();
        page.Items[1].ExpiresAt.Should().BeNull();
        page.Items[1].IsOurDns.Should().BeTrue();
    }

    /// <summary>A list that does not say how long it is has no size, and an answer with no list throws.</summary>
    [Fact]
    public void ReadList_WithoutPaging_HasNoSize_AndWithoutAListThrows()
    {
        var page = NamecheapDomainReader.ReadList(
            Response("<DomainGetListResult/>"),
            "namecheap.domains.getList");
        var act = () => NamecheapDomainReader.ReadList(Response("<Other/>"), "namecheap.domains.getList");

        page.Items.Should().BeEmpty();
        page.TotalItems.Should().BeNull();
        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>The information about a domain reads the dates and the state of the privacy subscription.</summary>
    /// <param name="guard">The privacy element.</param>
    /// <param name="privacy">The expected state.</param>
    /// <param name="id">The expected id of the subscription.</param>
    [Theory]
    [InlineData("""<Whoisguard Enabled="True"><ID>77</ID></Whoisguard>""", NamecheapPrivacy.Enabled, "77")]
    [InlineData("""<Whoisguard Enabled="False"><ID>77</ID></Whoisguard>""", NamecheapPrivacy.Disabled, "77")]
    [InlineData("""<Whoisguard Enabled="False"><ID>0</ID></Whoisguard>""", NamecheapPrivacy.NotPresent, null)]
    [InlineData("""<Whoisguard Enabled="False"><ID/></Whoisguard>""", NamecheapPrivacy.NotPresent, null)]
    [InlineData("", NamecheapPrivacy.NotPresent, null)]
    public void ReadInfo_ReadsTheDatesAndThePrivacy(string guard, NamecheapPrivacy privacy, string? id)
    {
        var response = Response(
            $"""
            <DomainGetInfoResult>
              <DomainDetails><CreatedDate>04/30/2021</CreatedDate><ExpiredDate>04/30/2027</ExpiredDate></DomainDetails>
              {guard}
            </DomainGetInfoResult>
            """);

        var info = NamecheapDomainReader.ReadInfo(response, "namecheap.domains.getInfo");

        info.CreatedAt.Should().Be(new DateTimeOffset(2021, 4, 30, 0, 0, 0, TimeSpan.Zero));
        info.ExpiresAt.Should().Be(new DateTimeOffset(2027, 4, 30, 0, 0, 0, TimeSpan.Zero));
        info.Privacy.Should().Be(privacy);
        info.PrivacyId.Should().Be(id);
    }

    /// <summary>An answer with no domain information throws.</summary>
    [Fact]
    public void ReadInfo_WithoutAResult_Throws()
    {
        var act = () => NamecheapDomainReader.ReadInfo(Response("<Other/>"), "namecheap.domains.getInfo");

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>The expiry of a renewal is read from its details, and is absent when the answer holds none.</summary>
    [Fact]
    public void ReadRenewedExpiry_ReadsTheExpiry_OrNone()
    {
        var with = XElement.Parse(
            "<DomainRenewResult><DomainDetails><ExpiredDate>04/30/2028</ExpiredDate></DomainDetails></DomainRenewResult>");
        var without = XElement.Parse("<DomainRenewResult/>");

        var expected = new DateTimeOffset(2028, 4, 30, 0, 0, 0, TimeSpan.Zero);

        NamecheapDomainReader.ReadRenewedExpiry(with).Should().Be(expected);
        NamecheapDomainReader.ReadRenewedExpiry(without).Should().BeNull();
    }

    /// <summary>A page of the transfer list is read as names, and an unnamed entry is dropped.</summary>
    [Fact]
    public void ReadTransfers_ReadsTheNamesAndTheSize()
    {
        var response = Response(
            """
            <TransferGetListResult><Transfer DomainName="example.com"/><Transfer DomainName=""/><Transfer/>
            <Transfer DomainName="other.net"/></TransferGetListResult><Paging><TotalItems>2</TotalItems></Paging>
            """);

        var page = NamecheapDomainReader.ReadTransfers(response, "namecheap.domains.transfer.getList");

        page.Items.Should().Equal("example.com", "other.net");
        page.TotalItems.Should().Be(2);
    }

    /// <summary>An answer with no transfer list throws.</summary>
    [Fact]
    public void ReadTransfers_WithoutAList_Throws()
    {
        var act = () => NamecheapDomainReader.ReadTransfers(
            Response("<Other/>"),
            "namecheap.domains.transfer.getList");

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }
}
