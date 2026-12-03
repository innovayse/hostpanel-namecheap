using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The operations that spend money: a purchase is reported as done only when Namecheap confirmed it, a refusal says why
/// without repeating Namecheap's sentence, and an answer that does not settle what happened is an exception the host
/// retries.
/// </summary>
public sealed class NamecheapPurchaseTests
{
    /// <summary>Builds a registration context for a name.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="contact">The contact.</param>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Register(string name, RegistrarContact? contact = null)
    {
        return new RegistrarRegisterContext(
            NamecheapSamples.Connection(),
            name,
            2,
            true,
            false,
            ["ns1.example.net", "ns2.example.net"],
            contact ?? NamecheapSamples.Contact());
    }

    /// <summary>
    /// A registration sends the name, the period, the privacy options, the nameservers and the contact for all four
    /// roles.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_SendsTheOrder_AndReadsTheExpiryOfTheNewDomain()
    {
        var harness = new NamecheapHarness();

        var result = await harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.ExpiresAt.Should().Be(new DateTimeOffset(FakeNamecheapServer.Today.AddYears(2)));
        result.Value.RequiresPolling.Should().BeFalse();
        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.Create).Form;
        form[NamecheapFields.DomainName].Should().Be("fresh.com");
        form[NamecheapFields.Years].Should().Be("2");
        form[NamecheapFields.AddFreeWhoisguard].Should().Be("yes");
        form[NamecheapFields.Nameservers].Should().Be("ns1.example.net,ns2.example.net");
        foreach (var role in new[] { "Registrant", "Tech", "Admin", "AuxBilling" })
        {
            form[role + "FirstName"].Should().Be(NamecheapSamples.ContactFirstName);
            form[role + "EmailAddress"].Should().Be(NamecheapSamples.ContactEmail);
            form[role + "Country"].Should().Be("US");
        }
    }

    /// <summary>
    /// A name that is registered elsewhere is refused as unavailable, with no sentence of Namecheap in the result.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_OfATakenName_IsRefusedAsUnavailable()
    {
        var harness = new NamecheapHarness();
        harness.Server.TakenElsewhere.Add("taken.com");

        var result = await harness.Plugin.RegisterAsync(Register("taken.com"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.DomainUnavailable);
        result.ToString().Should().NotContain(FakeNamecheapServer.ErrorSentence);
    }

    /// <summary>
    /// A registration whose answer was lost goes through at Namecheap, and its retry is refused as unavailable because
    /// the account holds the name. When the list did not show the name before the order, that refusal is checked
    /// against the account again, so the order counts as placed.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_RefusedAsUnavailableButHeldByTheAccountNow_IsAlreadyApplied()
    {
        var harness = new NamecheapHarness();
        harness.Server.TakenElsewhere.Add("held.com");
        harness.Server.HoldAfterRefusal = "held.com";

        var result = await harness.Plugin.RegisterAsync(Register("held.com"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.Create).Should().Be(1);
    }

    /// <summary>A name the account already holds is found before it is ordered, so it is not ordered at all.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_OfAHeldName_IsAlreadyApplied_AndNotOrdered()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain("held.com");

        var result = await harness.Plugin.RegisterAsync(Register("held.com"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.Create).Should().Be(0);
    }

    /// <summary>
    /// An error number that is not a listed refusal, such as Namecheap's "unknown exceptions" or an error of its
    /// upstream registry, does not say whether the order went through, so the call throws and the host retries instead
    /// of refunding a domain that may exist.
    /// </summary>
    /// <param name="number">The error number.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("5050900")]
    [InlineData("5050169")]
    [InlineData("5019169")]
    [InlineData("3050900")]
    [InlineData("3031510")]
    [InlineData("2528166")]
    public async Task Register_WithAnUnlistedErrorNumber_Throws(string number)
    {
        var harness = new NamecheapHarness();
        harness.Server.FailWith(NamecheapCommands.Create, number);

        var act = () => harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>()).Which;
        thrown.Message.Should().NotContain(FakeNamecheapServer.ErrorSentence).And.NotContain(number);
        harness.LoggedText.Should().Contain(number).And.NotContain(FakeNamecheapServer.ErrorSentence);
    }

    /// <summary>
    /// The number the list uses for "domain not found" is no balance error: a registration answered with it is read as
    /// a domain the account does not hold, as the list says.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithTheDomainNotFoundNumber_IsNotReadAsTooLittleBalance()
    {
        var harness = new NamecheapHarness();
        harness.Server.FailWith(NamecheapCommands.Create, "2019166");

        var result = await harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A top level domain Namecheap does not sell through its API is refused with its own reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_OfAnUnsupportedTld_IsRefusedAsTldNotSupported()
    {
        var harness = new NamecheapHarness();
        harness.Server.FailWith(NamecheapCommands.Create, "2030280");

        var result = await harness.Plugin.RegisterAsync(Register("fresh.example"), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.TldNotSupported);
    }

    /// <summary>
    /// A contact that lacks a detail is refused before anything is ordered, and its details are not logged.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnIncompleteContact_IsRefusedBeforeAnythingIsSent()
    {
        var harness = new NamecheapHarness();
        var contact = NamecheapSamples.Contact() with { Phone = " " };

        var result = await harness.Plugin.RegisterAsync(Register("fresh.com", contact), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        harness.Server.Requests.Should().BeEmpty();
        harness.LoggedText.Should().NotContain(NamecheapSamples.ContactEmail);
    }

    /// <summary>A period Namecheap does not sell is refused before anything is sent.</summary>
    /// <param name="years">The period.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Register_WithAnInvalidPeriod_IsRefusedBeforeAnythingIsSent(int years)
    {
        var harness = new NamecheapHarness();
        var context = Register("fresh.com") with { Years = years };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// An OK envelope that does not say the domain was registered settles nothing: the host is told to retry.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnUnconfirmedAnswer_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.LeaveRegistrationUnconfirmed = true;

        var act = () => harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A request that fails is an unknown outcome, so it throws and the host retries.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenNamecheapIsDown_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.Down = true;

        var act = () => harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<PluginHttpException>()).Which;
        thrown.Fault.Should().Be(PluginHttpFault.Transport);
    }

    /// <summary>An answer that is not XML is an unknown outcome, and its text is not repeated.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnAnswerThatIsNotXml_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = "<html>Bad gateway for secret-customer.example</html";

        var act = () => harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>()).Which;
        thrown.Message.Should().NotContain("secret-customer.example");
    }

    /// <summary>An error status is an unknown outcome.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnErrorStatus_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.Status = HttpStatusCode.BadGateway;

        var act = () => harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    /// <summary>
    /// An answer that announces more than anything this API gives is refused before it is read: it is an unexpected
    /// reply, an unknown outcome the host retries.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnAnswerBeyondTheSizeLimit_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = new string('x', (int)NamecheapResponseLimit.Max + 1);

        var act = () => harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>
    /// An answer that announces no length and turns out larger than the limit is refused while it is read.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnUnsizedAnswerBeyondTheSizeLimit_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.Unsized = true;
        harness.Server.RawReply = new string('x', (int)NamecheapResponseLimit.Max + 1);

        var act = () => harness.Plugin.RegisterAsync(Register("fresh.com"), CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A premium name is available with the reason Premium and the price Namecheap quotes.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Availability_OfAPremiumName_CarriesItsPrice()
    {
        var harness = new NamecheapHarness();
        harness.Server.PremiumNames.Add("premium.com");

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(NamecheapSamples.Connection(), "premium.com"),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.IsAvailable.Should().BeTrue();
        result.Value.Reason.Should().Be(RegistrarAvailabilityReason.Premium);
        result.Value.PremiumPrice.Should().Be(new RegistrarPremiumPrice("USD", 2500m, 2400m));
    }

    /// <summary>
    /// A premium name is never ordered, because the host cannot acknowledge its price: the order is refused and nothing
    /// is sent to buy it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_OfAPremiumName_IsRefusedAndNothingIsBought()
    {
        var harness = new NamecheapHarness();
        harness.Server.PremiumNames.Add("premium.com");

        var result = await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(
                NamecheapSamples.Connection(),
                "premium.com",
                1,
                false,
                false,
                [],
                NamecheapSamples.Contact()),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.DomainUnavailable);
        harness.Server.CountOf("namecheap.domains.create").Should().Be(0);
    }

    /// <summary>A free name is available, a held name and a name taken elsewhere are not.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Availability_ReportsFreeHeldAndTakenNames()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain("held.com");
        harness.Server.TakenElsewhere.Add("taken.com");

        var free = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(NamecheapSamples.Connection(), "free.com"),
            CancellationToken.None);
        var held = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(NamecheapSamples.Connection(), "held.com"),
            CancellationToken.None);
        var taken = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(NamecheapSamples.Connection(), "taken.com"),
            CancellationToken.None);

        free.Value!.IsAvailable.Should().BeTrue();
        held.Value!.IsAvailable.Should().BeFalse();
        taken.Value!.IsAvailable.Should().BeFalse();
    }

    /// <summary>
    /// A transfer sends the authorization code as it is when it is letters and digits, and for one year.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_SendsAPlainCodeAsItIs()
    {
        var harness = new NamecheapHarness();
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            true,
            NamecheapSamples.Contact());

        await harness.Plugin.TransferAsync(context, CancellationToken.None);

        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.TransferCreate).Form;
        form[NamecheapFields.EppCode].Should().Be(NamecheapSamples.EppCode);
        form[NamecheapFields.Years].Should().Be("1");
        form[NamecheapFields.AddFreeWhoisguard].Should().Be("yes");
    }

    /// <summary>A code with special characters is sent base64 encoded behind the prefix Namecheap asks for.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_SendsACodeWithSpecialCharactersBase64Encoded()
    {
        var harness = new NamecheapHarness();
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            "r6790l&89k$68>",
            false,
            NamecheapSamples.Contact());

        await harness.Plugin.TransferAsync(context, CancellationToken.None);

        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.TransferCreate)
            .Form[NamecheapFields.EppCode].Should().Be("base64:cjY3OTBsJjg5ayQ2OD4=");
    }

    /// <summary>A transfer without a code is refused before anything is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_WithoutACode_IsRefusedAsEppCodeInvalid()
    {
        var harness = new NamecheapHarness();
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            " ",
            false,
            NamecheapSamples.Contact());

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.EppCodeInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A domain the account already holds is the earlier transfer: it is not ordered again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_OfAHeldDomain_IsAlreadyApplied_AndNotOrderedAgain()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain("moved.com");
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RequiresPolling.Should().BeFalse();
        harness.Server.CountOf(NamecheapCommands.TransferCreate).Should().Be(0);
    }

    /// <summary>
    /// A transfer already in progress, which Namecheap lists under the transfers that are not finished whatever its
    /// description says, is the earlier attempt: it is not ordered again and the host keeps polling.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_OfADomainInProgress_IsAlreadyApplied_AndNotOrderedAgain()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddTransfer("moved.com", "INPROGRESS");
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RequiresPolling.Should().BeTrue();
        harness.Server.CountOf(NamecheapCommands.TransferCreate).Should().Be(0);
        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.TransferGetList)
            .Form[NamecheapFields.ListType].Should().Be(NamecheapFields.ListInProgress);
    }

    /// <summary>A transfer that was cancelled earlier does not stop a new one.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_OfADomainWhoseEarlierTransferWasCancelled_IsOrdered()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddTransfer("moved.com", "CANCELLED");
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.CountOf(NamecheapCommands.TransferCreate).Should().Be(1);
    }

    /// <summary>A transfer Namecheap refuses with a listed number is a refusal with a reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_RefusedByNamecheap_IsARefusal()
    {
        var harness = new NamecheapHarness();
        harness.Server.FailWith(NamecheapCommands.TransferCreate, "2030280");
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.TldNotSupported);
    }

    /// <summary>A transfer answered with an error number that is not a listed refusal is an unknown outcome.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_WithAnUnlistedErrorNumber_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.FailWith(NamecheapCommands.TransferCreate, "5050900");
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());

        var act = () => harness.Plugin.TransferAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>
    /// A domain whose expiry is already at or past the held expiry plus the years is not renewed again.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_OfADomainAlreadyRenewed_IsAlreadyApplied_AndNotSent()
    {
        var harness = new NamecheapHarness();
        var held = new DateTimeOffset(FakeNamecheapServer.Today.AddYears(1));
        harness.Server.AddDomain(NamecheapSamples.DomainName, FakeNamecheapServer.Today.AddYears(3));
        var context = new RegistrarRenewContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), 2, held);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.Renew).Should().Be(0);
    }

    /// <summary>A renewal with no expiry from the host renews and answers the expiry Namecheap reports.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WithoutAHeldExpiry_RenewsAndAnswersTheNewExpiry()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName, FakeNamecheapServer.Today.AddYears(1));
        var context = new RegistrarRenewContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), 1, null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.ExpiresAt.Should().Be(new DateTimeOffset(FakeNamecheapServer.Today.AddYears(2)));
        harness.Server.Requests.Single(request => request.Command == NamecheapCommands.Renew)
            .Form[NamecheapFields.Years].Should().Be("1");
    }

    /// <summary>A refused renewal is never turned into a success because the account holds the domain.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_RefusedByNamecheap_IsARefusal_EvenForAHeldDomain()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        harness.Server.FailWith(NamecheapCommands.Renew, "2033409");
        var context = new RegistrarRenewContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), 1, null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>
    /// A renewal sent without the expiry the host held has nothing to compare, so it renews on every call: the risk of
    /// a repeated charge the README describes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WithoutTheHeldExpiry_RenewsOnEveryCall()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        var context = new RegistrarRenewContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), 1, null);

        await harness.Plugin.RenewAsync(context, CancellationToken.None);
        var repeat = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        repeat.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.CountOf(NamecheapCommands.Renew).Should().Be(2);
    }

    /// <summary>
    /// A number whose meaning differs from command to command is not read as a refusal: the renewal throws, so the host
    /// retries instead of treating the order as refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WithANumberThatMeansDifferentThingsPerCommand_Throws()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        harness.Server.FailWith(NamecheapCommands.Renew, "2030166");
        var context = new RegistrarRenewContext(NamecheapSamples.Connection(), NamecheapSamples.Domain(), 1, null);

        var act = () => harness.Plugin.RenewAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
    }

    /// <summary>
    /// When the host holds an expiry but Namecheap reports none, a repeat cannot be told from a first call, so the call
    /// throws.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WhenNamecheapReportsNoExpiry_Throws()
    {
        var harness = new NamecheapHarness();
        var context = new RegistrarRenewContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            1,
            FakeNamecheapServer.Today);
        harness.Server.RawReply = """
            <?xml version="1.0"?><ApiResponse Status="OK"><CommandResponse><DomainGetListResult>
            <Domain ID="1" Name="example.com" IsLocked="false" IsOurDNS="true" /></DomainGetListResult><Paging>
            <TotalItems>1</TotalItems></Paging></CommandResponse></ApiResponse>
            """;

        var act = () => harness.Plugin.RenewAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        harness.Server.CountOf(NamecheapCommands.Renew).Should().Be(0);
    }

    /// <summary>
    /// A transfer that is still in progress keeps the host polling; a cancelled one is refused; a held domain is
    /// active; a name with no transfer at all is not found. Each kind is asked for in its own list, because the
    /// description of a transfer is free text.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckDomainActive_FollowsTheTransfer()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddTransfer("pending.com", "INPROGRESS");
        harness.Server.AddTransfer("failed.com", "CANCELLED");
        harness.Server.AddDomain("done.com");

        var pending = await harness.Plugin.CheckDomainActiveAsync(
            NamecheapSamples.DomainContext("pending.com"),
            CancellationToken.None);
        var failed = await harness.Plugin.CheckDomainActiveAsync(
            NamecheapSamples.DomainContext("failed.com"),
            CancellationToken.None);
        var done = await harness.Plugin.CheckDomainActiveAsync(
            NamecheapSamples.DomainContext("done.com"),
            CancellationToken.None);
        var unknown = await harness.Plugin.CheckDomainActiveAsync(
            NamecheapSamples.DomainContext("nothing.com"),
            CancellationToken.None);

        pending.Value!.RequiresPolling.Should().BeTrue();
        failed.Reason.Should().Be(RegistrarRefusalReason.TransferNotAllowed);
        done.Value!.RequiresPolling.Should().BeFalse();
        done.Value.ExpiresAt.Should().NotBeNull();
        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        var listTypes = harness.Server.Requests
            .Where(request => request.Command == NamecheapCommands.TransferGetList)
            .Select(request => request.Form[NamecheapFields.ListType])
            .Distinct();
        listTypes.Should().BeEquivalentTo(NamecheapFields.ListInProgress, NamecheapFields.ListCancelled);
    }

    /// <summary>
    /// Role contacts go to their own prefixes; the registrant keeps its own and a role without a contact uses it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_SendsTheRoleContactsUnderTheirOwnPrefixes()
    {
        var harness = new NamecheapHarness();
        var context = Register("roles.com") with
        {
            RoleContacts = new RegistrarRoleContacts(null, NamecheapSamples.OtherContact(), null),
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var form = harness.Server.Requests.Single(request => request.Command == NamecheapCommands.Create).Form;
        form["RegistrantEmailAddress"].Should().Be(NamecheapSamples.ContactEmail);
        form["AdminEmailAddress"].Should().Be(NamecheapSamples.ContactEmail);
        form["TechEmailAddress"].Should().Be(NamecheapSamples.OtherContactEmail);
        form["AuxBillingEmailAddress"].Should().Be(NamecheapSamples.ContactEmail);
    }

    /// <summary>A role contact that is incomplete refuses the order before anything is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnIncompleteRoleContact_IsRefusedAndNothingIsSent()
    {
        var harness = new NamecheapHarness();
        var context = Register("roles.com") with
        {
            RoleContacts = new RegistrarRoleContacts(
                null,
                null,
                NamecheapSamples.OtherContact() with { Phone = string.Empty }),
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A registration that carries registry attributes is refused, because the plugin cannot send them, and nothing
    /// reaches Namecheap, not even the lookup of the account.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithRegistryAttributes_IsRefusedAndNothingIsSent()
    {
        var harness = new NamecheapHarness();
        var context = Register("attributes.us") with
        {
            ExtendedAttributes = new Dictionary<string, string> { ["nexus"] = "c11" },
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
        harness.LoggedText.Should().NotContain("c11");
    }

    /// <summary>A transfer that carries registry attributes is refused for the same reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_WithRegistryAttributes_IsRefusedAndNothingIsSent()
    {
        var harness = new NamecheapHarness();
        var context = new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.us",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact())
        {
            ExtendedAttributes = new Dictionary<string, string> { ["nexus"] = "c11" },
        };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }
}
