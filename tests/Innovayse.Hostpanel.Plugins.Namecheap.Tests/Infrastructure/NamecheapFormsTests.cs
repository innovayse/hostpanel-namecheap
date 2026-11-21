using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>The parameters of each Namecheap command: which field carries which value.</summary>
public sealed class NamecheapFormsTests
{
    /// <summary>The domain the forms address.</summary>
    private static readonly NamecheapDomainName Domain = NamecheapDomainName.TrySplit("example.co.uk").Present();

    /// <summary>A domain is addressed by its whole name, or by its two parts.</summary>
    [Fact]
    public void Domain_AndSplit_AddressTheName()
    {
        NamecheapForms.Domain(Domain).Should().Equal(
            new Dictionary<string, string> { [NamecheapFields.DomainName] = "example.co.uk" });
        NamecheapForms.Split(Domain).Should().Equal(
            new Dictionary<string, string> { [NamecheapFields.Sld] = "example", [NamecheapFields.Tld] = "co.uk" });
    }

    /// <summary>The availability check names the domain in the list field.</summary>
    [Fact]
    public void Check_NamesTheDomainInTheList()
    {
        NamecheapForms.Check(Domain)[NamecheapFields.DomainList].Should().Be("example.co.uk");
    }

    /// <summary>A search carries the term, the page and the size.</summary>
    [Fact]
    public void List_CarriesTheTermThePageAndTheSize()
    {
        var form = NamecheapForms.List("example.com", 3, 100);

        form[NamecheapFields.SearchTerm].Should().Be("example.com");
        form[NamecheapFields.Page].Should().Be("3");
        form[NamecheapFields.PageSize].Should().Be("100");
    }

    /// <summary>A transfer search is a search of the largest page filtered by the kind of transfer.</summary>
    /// <param name="status">The kind of transfer.</param>
    /// <param name="listType">The expected list type.</param>
    [Theory]
    [InlineData(NamecheapTransferStatus.InProgress, NamecheapFields.ListInProgress)]
    [InlineData(NamecheapTransferStatus.Cancelled, NamecheapFields.ListCancelled)]
    public void TransferList_FiltersByTheKindOfTransfer(NamecheapTransferStatus status, string listType)
    {
        var form = NamecheapForms.TransferList(Domain, 2, status);

        form[NamecheapFields.ListType].Should().Be(listType);
        form[NamecheapFields.SearchTerm].Should().Be("example.co.uk");
        form[NamecheapFields.Page].Should().Be("2");
        form[NamecheapFields.PageSize].Should().Be(NamecheapPaging.ListPageSize.ToString());
    }

    /// <summary>A kind of transfer the plugin does not ask for is refused.</summary>
    [Fact]
    public void TransferList_WithAnUnknownKind_Throws()
    {
        var act = () => NamecheapForms.TransferList(Domain, 1, (NamecheapTransferStatus)99);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    /// <summary>The count of the account is the first page of the least size.</summary>
    [Fact]
    public void Count_IsTheFirstPageOfTheLeastSize()
    {
        var form = NamecheapForms.Count();

        form[NamecheapFields.Page].Should().Be("1");
        form[NamecheapFields.PageSize].Should().Be(NamecheapPaging.CountPageSize.ToString());
    }

    /// <summary>A registration carries the term, the privacy switches, the nameservers and the contact.</summary>
    [Fact]
    public void Register_CarriesTheTermThePrivacyTheNameserversAndTheContact()
    {
        string[] nameservers = ["ns1.example.test", "ns2.example.test"];

        var contacts = NamecheapContactSet.From(NamecheapSamples.Contact(), RegistrarRoleContacts.None);

        var form = NamecheapForms.Register(Domain, 2, true, nameservers, contacts);

        form[NamecheapFields.Years].Should().Be("2");
        form[NamecheapFields.AddFreeWhoisguard].Should().Be("yes");
        form[NamecheapFields.WgEnabled].Should().Be("yes");
        form[NamecheapFields.Nameservers].Should().Be("ns1.example.test,ns2.example.test");
        form.Values.Should().Contain(NamecheapSamples.ContactEmail);
    }

    /// <summary>A registration without nameservers leaves the field out, and without privacy says no.</summary>
    [Fact]
    public void Register_WithoutNameserversOrPrivacy_LeavesTheNameserversOut_AndSaysNo()
    {
        var contacts = NamecheapContactSet.From(NamecheapSamples.Contact(), RegistrarRoleContacts.None);

        var form = NamecheapForms.Register(Domain, 1, false, [], contacts);

        form.Should().NotContainKey(NamecheapFields.Nameservers);
        form[NamecheapFields.AddFreeWhoisguard].Should().Be("no");
        form[NamecheapFields.WgEnabled].Should().Be("no");
    }

    /// <summary>A transfer is bought for the one year term and carries the code in its wire form.</summary>
    [Fact]
    public void Transfer_CarriesTheOneYearTermTheCodeAndThePrivacy()
    {
        var form = NamecheapForms.Transfer(Domain, NamecheapSamples.EppCode, false);

        form[NamecheapFields.Years].Should().Be(NamecheapLimits.TransferYears.ToString());
        form[NamecheapFields.EppCode].Should().Be(NamecheapSamples.EppCode);
        form[NamecheapFields.AddFreeWhoisguard].Should().Be("no");
        form[NamecheapFields.WgEnable].Should().Be("no");
    }

    /// <summary>A code with a character outside letters and digits is sent in its encoded form, and privacy says yes.</summary>
    [Fact]
    public void Transfer_WithASymbolInTheCode_EncodesIt()
    {
        var form = NamecheapForms.Transfer(Domain, "a+b/c", true);

        form[NamecheapFields.EppCode].Should().StartWith(NamecheapFields.Base64Prefix);
        form[NamecheapFields.WgEnable].Should().Be("yes");
    }

    /// <summary>A renewal carries the domain and the term.</summary>
    [Fact]
    public void Renew_CarriesTheDomainAndTheTerm()
    {
        var form = NamecheapForms.Renew(Domain, 3);

        form[NamecheapFields.DomainName].Should().Be("example.co.uk");
        form[NamecheapFields.Years].Should().Be("3");
    }

    /// <summary>The registrar lock is written as the lock or unlock action.</summary>
    /// <param name="locked">The wanted state.</param>
    /// <param name="action">The expected action word.</param>
    [Theory]
    [InlineData(true, NamecheapFields.Lock)]
    [InlineData(false, NamecheapFields.Unlock)]
    public void RegistrarLock_IsWrittenAsAnAction(bool locked, string action)
    {
        NamecheapForms.RegistrarLock(Domain, locked)[NamecheapFields.LockAction].Should().Be(action);
    }

    /// <summary>A privacy switch on carries the address mail is forwarded to, a switch off does not.</summary>
    [Fact]
    public void Privacy_CarriesTheForwardingAddressOnlyWhenSwitchedOn()
    {
        var on = NamecheapForms.Privacy("77", true, "owner@example.test");
        var onWithoutAddress = NamecheapForms.Privacy("77", true, null);
        var off = NamecheapForms.Privacy("77", false, "owner@example.test");

        on[NamecheapFields.WhoisguardId].Should().Be("77");
        on[NamecheapFields.ForwardedToEmail].Should().Be("owner@example.test");
        onWithoutAddress[NamecheapFields.ForwardedToEmail].Should().BeEmpty();
        off.Should().NotContainKey(NamecheapFields.ForwardedToEmail);
    }

    /// <summary>A contact change carries the domain and the contact.</summary>
    [Fact]
    public void Contact_CarriesTheDomainAndTheContact()
    {
        var contacts = NamecheapContactSet.From(NamecheapSamples.Contact(), RegistrarRoleContacts.None);

        var form = NamecheapForms.Contact(Domain, contacts);

        form[NamecheapFields.DomainName].Should().Be("example.co.uk");
        form.Values.Should().Contain(NamecheapSamples.ContactEmail);
    }

    /// <summary>
    /// Each role of a registration gets its own contact under its own prefix: the technical, administrative and billing
    /// prefixes carry the role contacts and the registrant prefix carries the registrant.
    /// </summary>
    [Fact]
    public void Register_WritesEachRoleFromItsOwnContact()
    {
        var roles = new RegistrarRoleContacts(null, NamecheapSamples.OtherContact(), null);

        var form = NamecheapForms.Register(
            Domain,
            1,
            false,
            [],
            NamecheapContactSet.From(NamecheapSamples.Contact(), roles));

        form[NamecheapFields.RegistrantRole + NamecheapFields.ContactEmail].Should().Be(NamecheapSamples.ContactEmail);
        form[NamecheapFields.AdminRole + NamecheapFields.ContactEmail].Should().Be(NamecheapSamples.ContactEmail);
        form[NamecheapFields.TechRole + NamecheapFields.ContactEmail].Should().Be(NamecheapSamples.OtherContactEmail);
        form[NamecheapFields.BillingRole + NamecheapFields.ContactEmail].Should().Be(NamecheapSamples.ContactEmail);
    }

    /// <summary>A contact change writes the contact of each role the same way.</summary>
    [Fact]
    public void Contact_WritesEachRoleFromItsOwnContact()
    {
        var roles = new RegistrarRoleContacts(NamecheapSamples.OtherContact(), null, NamecheapSamples.OtherContact());

        var form = NamecheapForms.Contact(Domain, NamecheapContactSet.From(NamecheapSamples.Contact(), roles));

        form[NamecheapFields.AdminRole + NamecheapFields.ContactFirstName].Should().Be("Tom");
        form[NamecheapFields.TechRole + NamecheapFields.ContactFirstName]
            .Should().Be(NamecheapSamples.ContactFirstName);
        form[NamecheapFields.BillingRole + NamecheapFields.ContactFirstName].Should().Be("Tom");
    }

    /// <summary>A list without a search term leaves the field out, with one it is sent.</summary>
    [Fact]
    public void List_SendsTheSearchTermOnlyWhenThereIsOne()
    {
        NamecheapForms.List(null, 2, 100).Should().NotContainKey(NamecheapFields.SearchTerm);
        NamecheapForms.List(string.Empty, 2, 100).Should().NotContainKey(NamecheapFields.SearchTerm);
        NamecheapForms.List("example.com", 2, 100)[NamecheapFields.SearchTerm].Should().Be("example.com");
    }

    /// <summary>Custom nameservers are written as one list with the two parts of the name.</summary>
    [Fact]
    public void Nameservers_AreOneListOnTheSplitName()
    {
        string[] nameservers = ["ns1.example.test", "ns2.example.test"];

        var form = NamecheapForms.Nameservers(Domain, nameservers);

        form[NamecheapFields.Sld].Should().Be("example");
        form[NamecheapFields.Nameservers].Should().Be("ns1.example.test,ns2.example.test");
    }

    /// <summary>
    /// The host records are numbered from one, the priority is written for a mail record only and the mail mode comes
    /// along.
    /// </summary>
    [Fact]
    public void Hosts_AreNumberedFromOne_WithThePriorityOfAMailRecordAndTheMode()
    {
        var zone = new NamecheapDnsZone(
            true,
            "MX",
            [
                new NamecheapDnsHost(null, "@", "A", "192.0.2.1", 300, 10),
                new NamecheapDnsHost(null, "mail", "MX", "mx.example.test.", 600, 5),
            ]);

        var form = NamecheapForms.Hosts(Domain, zone);

        form[NamecheapFields.EmailType].Should().Be("MX");
        form[NamecheapFields.HostNamePrefix + "1"].Should().Be("@");
        form[NamecheapFields.RecordTypePrefix + "1"].Should().Be("A");
        form[NamecheapFields.AddressPrefix + "1"].Should().Be("192.0.2.1");
        form[NamecheapFields.TtlPrefix + "1"].Should().Be("300");
        form.Should().NotContainKey(NamecheapFields.MxPrefPrefix + "1");
        form[NamecheapFields.HostNamePrefix + "2"].Should().Be("mail");
        form[NamecheapFields.MxPrefPrefix + "2"].Should().Be("5");
    }

    /// <summary>A zone with no mail mode writes none.</summary>
    [Fact]
    public void Hosts_WithoutAMailMode_WriteNone()
    {
        var zone = new NamecheapDnsZone(true, null, []);

        NamecheapForms.Hosts(Domain, zone).Should().NotContainKey(NamecheapFields.EmailType);
    }

    /// <summary>The forwarding rules are numbered from one.</summary>
    [Fact]
    public void EmailForwards_AreNumberedFromOne()
    {
        var form = NamecheapForms.EmailForwards(
            Domain,
            [new NamecheapEmailForward("info", "a@example.test"), new NamecheapEmailForward("sales", "b@example.test")]);

        form[NamecheapFields.MailBoxPrefix + "1"].Should().Be("info");
        form[NamecheapFields.ForwardToPrefix + "1"].Should().Be("a@example.test");
        form[NamecheapFields.MailBoxPrefix + "2"].Should().Be("sales");
        form[NamecheapFields.ForwardToPrefix + "2"].Should().Be("b@example.test");
    }

    /// <summary>The price list asks for the domain products.</summary>
    [Fact]
    public void Pricing_AsksForTheDomainProducts()
    {
        NamecheapForms.Pricing()[NamecheapFields.ProductType].Should().Be(NamecheapFields.DomainProduct);
    }
}
