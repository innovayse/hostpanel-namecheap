using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The operations that change the settings of a domain: the lock, privacy, the contact and the nameservers.
/// </summary>
public sealed class NamecheapDomainSettingsTests
{
    /// <summary>Locking a domain sends the lock action and the domain; unlocking sends the other one.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Lock_SendsTheActionForTheWantedState()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var lockResult = await harness.Plugin.SetRegistrarLockAsync(
            NamecheapSamples.Flag(true),
            CancellationToken.None);
        var unlockResult = await harness.Plugin.SetRegistrarLockAsync(
            NamecheapSamples.Flag(false),
            CancellationToken.None);

        lockResult.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        unlockResult.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var actions = harness.Server.Requests
            .Where(request => request.Command == NamecheapCommands.SetRegistrarLock)
            .Select(request => request.Form[NamecheapFields.LockAction]);
        actions.Should().Equal("LOCK", "UNLOCK");
    }

    /// <summary>A refusal of a change that is not a purchase is a refusal with a reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Lock_RefusedByNamecheap_IsARefusal()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        harness.Server.FailWith(NamecheapCommands.SetRegistrarLock, "1017150");

        var result = await harness.Plugin.SetRegistrarLockAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>Switching privacy on forwards its mail to the registrant's address, which Namecheap requires.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Privacy_SwitchedOn_ForwardsToTheRegistrantAddress()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.PrivacyId = "9001";
        domain.Registrant["EmailAddress"] = NamecheapSamples.ContactEmail;

        var result = await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.PrivacyEnabled.Should().BeTrue();
        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.PrivacyEnable).Form;
        form[NamecheapFields.WhoisguardId].Should().Be("9001");
        form[NamecheapFields.ForwardedToEmail].Should().Be(NamecheapSamples.ContactEmail);
    }

    /// <summary>
    /// When the registrant cannot be read, switching privacy on reports why, instead of blaming the contact: a refusal
    /// of access is access denied, and nothing is switched.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Privacy_SwitchedOn_WhenTheContactCannotBeRead_ReportsTheRealFailure()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).PrivacyId = "9001";
        harness.Server.FailWith(NamecheapCommands.GetContacts, "1017150");

        var result = await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.CountOf(NamecheapCommands.PrivacyEnable).Should().Be(0);
    }

    /// <summary>
    /// A registrant with no e-mail address is a contact that is not valid for privacy mail, and nothing is switched.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Privacy_SwitchedOn_WithoutARegistrantAddress_IsRefusedAsContactInvalid()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).PrivacyId = "9001";

        var result = await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        harness.Server.CountOf(NamecheapCommands.PrivacyEnable).Should().Be(0);
    }

    /// <summary>Switching privacy off needs no address and sends none.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Privacy_SwitchedOff_SendsNoAddress()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.PrivacyId = "9001";
        domain.PrivacyEnabled = true;

        var result = await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(false), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        domain.PrivacyEnabled.Should().BeFalse();
        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.PrivacyDisable)
            .Form.Should().NotContainKey(NamecheapFields.ForwardedToEmail);
    }

    /// <summary>
    /// A domain with no privacy subscription cannot have it switched on, and is already without it when switching off.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Privacy_WithoutASubscription_CannotBeSwitchedOn_ButIsAlreadyOff()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var on = await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(true), CancellationToken.None);
        var off = await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(false), CancellationToken.None);

        on.Outcome.Should().Be(PanelOperationOutcome.Refused);
        on.Reason.Should().Be(RegistrarRefusalReason.Other);
        off.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.PrivacyEnable).Should().Be(0);
    }

    /// <summary>The registrant contact is read from the registrant block and nothing else.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetContact_ReadsTheRegistrant()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        domain.Registrant["FirstName"] = "Jane";
        domain.Registrant["LastName"] = "Doe";
        domain.Registrant["OrganizationName"] = string.Empty;
        domain.Registrant["EmailAddress"] = NamecheapSamples.ContactEmail;
        domain.Registrant["Address2"] = string.Empty;
        domain.Registrant["Country"] = "US";

        var result = await harness.Plugin.GetContactAsync(NamecheapSamples.DomainContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.FirstName.Should().Be("Jane");
        result.Value.Organization.Should().BeNull();
        result.Value.Address2.Should().BeNull();
        result.Value.Email.Should().Be(NamecheapSamples.ContactEmail);
    }

    /// <summary>
    /// A changed contact is sent for all four roles; an incomplete one is refused before anything is sent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_SendsAllFourRoles_AndRefusesAnIncompleteContact()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var sent = await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.Contact()),
            CancellationToken.None);
        var refused = await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.Contact() with { Email = string.Empty }),
            CancellationToken.None);

        sent.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        refused.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.SetContacts).Form;
        form["TechEmailAddress"].Should().Be(NamecheapSamples.ContactEmail);
        form["AuxBillingLastName"].Should().Be("Doe");
    }

    /// <summary>
    /// Role contacts are sent under their own prefixes, and a registrant that is unchanged does not hide a changed
    /// role, because only the registrant can be read back.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_WithARoleContact_IsSentEvenWhenTheRegistrantIsUnchanged()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        var registrant = new Dictionary<string, string>
        {
            ["FirstName"] = "Jane",
            ["LastName"] = "Doe",
            ["OrganizationName"] = "Acme Example",
            ["EmailAddress"] = NamecheapSamples.ContactEmail,
            ["Phone"] = "+1.5550100123",
            ["Address1"] = "1 Example Street",
            ["Address2"] = string.Empty,
            ["City"] = "Springfield",
            ["StateProvince"] = "IL",
            ["PostalCode"] = "62701",
            ["Country"] = "US",
        };
        foreach (var (field, value) in registrant)
        {
            domain.Registrant[field] = value;
        }

        var result = await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.Contact())
            {
                RoleContacts = new RegistrarRoleContacts(null, NamecheapSamples.OtherContact(), null),
            },
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.SetContacts).Form;
        form["TechEmailAddress"].Should().Be(NamecheapSamples.OtherContactEmail);
        form["AdminEmailAddress"].Should().Be(NamecheapSamples.ContactEmail);
    }

    /// <summary>A role contact that is incomplete is refused before anything is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_WithAnIncompleteRoleContact_IsRefusedAndNothingIsSent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var result = await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.Contact())
            {
                RoleContacts = new RegistrarRoleContacts(
                    NamecheapSamples.OtherContact() with { Email = string.Empty },
                    null,
                    null),
            },
            CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        harness.Server.CountOf(NamecheapCommands.SetContacts).Should().Be(0);
    }

    /// <summary>A contact change that carries registry attributes is refused, because they cannot be sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_WithRegistryAttributes_IsRefusedAndNothingIsSent()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var result = await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.Contact())
            {
                ExtendedAttributes = new Dictionary<string, string> { ["nexus"] = "c11" },
            },
            CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A contact that differs only in case or white space is the same contact and is not sent again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_WithTheSameContact_IsAlreadyApplied()
    {
        var harness = new NamecheapHarness();
        var domain = harness.Server.AddDomain(NamecheapSamples.DomainName);
        var registrant = new Dictionary<string, string>
        {
            ["FirstName"] = " JANE ",
            ["LastName"] = "Doe",
            ["OrganizationName"] = "Acme Example",
            ["EmailAddress"] = NamecheapSamples.ContactEmail,
            ["Phone"] = "+1.5550100123",
            ["Address1"] = "1 Example Street",
            ["Address2"] = string.Empty,
            ["City"] = "Springfield",
            ["StateProvince"] = "IL",
            ["PostalCode"] = "62701",
            ["Country"] = "US",
        };
        foreach (var (field, value) in registrant)
        {
            domain.Registrant[field] = value;
        }

        var result = await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.Contact()),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.SetContacts).Should().Be(0);
    }

    /// <summary>
    /// The nameservers are sent as one comma separated list, and an empty or blank list is refused before anything is
    /// sent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetNameservers_SendsTheList_AndRefusesAnEmptyOne()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var sent = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                ["ns1.example.net", " ns2.example.net "]),
            CancellationToken.None);
        var empty = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                []),
            CancellationToken.None);
        var blank = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                ["ns1.example.net", " "]),
            CancellationToken.None);

        sent.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        empty.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        blank.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.DnsSetCustom)
            .Form[NamecheapFields.Nameservers].Should().Be("ns1.example.net,ns2.example.net");
    }

    /// <summary>The same nameservers, in the same order and in any case, are not sent again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetNameservers_WithTheCurrentList_IsAlreadyApplied()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var result = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                ["DNS1.registrar-servers.test", "dns2.registrar-servers.test"]),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.DnsSetCustom).Should().Be(0);
    }

    /// <summary>The operations Namecheap's API does not have are not supported and send nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task OperationsNamecheapDoesNotHave_AreNotSupported_AndSendNothing()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);

        var cancel = await harness.Plugin.CancelTransferAsync(NamecheapSamples.DomainContext(), CancellationToken.None);
        var code = await harness.Plugin.GetEppCodeAsync(NamecheapSamples.DomainContext(), CancellationToken.None);
        var autoRenew = await harness.Plugin.SetAutoRenewAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        cancel.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        code.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        autoRenew.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        harness.Server.Requests.Should().BeEmpty();
    }
}
