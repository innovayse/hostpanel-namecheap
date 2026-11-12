using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// How the plugin looks a name up in the lists Namecheap pages: it reads on until it finds the exact name or the list
/// ends, and it gives up after a fixed number of pages instead of reading a list without end.
/// </summary>
public sealed class NamecheapListPagingTests
{
    /// <summary>The name looked up; every other name in the lists contains it, so a search finds them all.</summary>
    private const string Target = "z.com";

    /// <summary>More names than one page of 100 holds, fewer than two pages.</summary>
    private const int MoreThanOnePage = 150;

    /// <summary>More names than the pages the plugin reads can hold.</summary>
    private const int MoreThanTheBound = 2100;

    /// <summary>The most pages the plugin reads for one name.</summary>
    private const int MaxPages = 20;

    /// <summary>Builds a name that contains the target, so the search term matches it.</summary>
    /// <param name="number">The number that makes the name unique.</param>
    /// <returns>The name.</returns>
    private static string Filler(int number)
    {
        return "a" + number.ToString("D5", CultureInfo.InvariantCulture) + Target;
    }

    /// <summary>Builds the context of an incoming transfer of the target.</summary>
    /// <returns>The context.</returns>
    private static RegistrarTransferContext TransferOfTarget()
    {
        return new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            Target,
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());
    }

    /// <summary>A name on the second page of the domain list is found there, and nothing is bought.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_FindsAHeldDomainOnTheSecondPage()
    {
        var harness = new NamecheapHarness();
        for (var number = 0; number < MoreThanOnePage; number++)
        {
            harness.Server.AddDomain(Filler(number));
        }

        harness.Server.AddDomain(Target);
        var context = new RegistrarRegisterContext(
            NamecheapSamples.Connection(),
            Target,
            1,
            false,
            false,
            [],
            NamecheapSamples.Contact());

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.CountOf(NamecheapCommands.GetList).Should().Be(2);
        harness.Server.CountOf(NamecheapCommands.Create).Should().Be(0);
        var pages = harness.Server.Requests
            .Where(request => request.Command == NamecheapCommands.GetList)
            .Select(request => request.Form[NamecheapFields.Page]);
        pages.Should().Equal("1", "2");
    }

    /// <summary>
    /// A list that goes on past the pages the plugin reads, with no exact match, is not taken for a list without the
    /// name: the call throws and nothing is bought.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheListOutgrowsTheBound_ThrowsAfterTheLastPage()
    {
        var harness = new NamecheapHarness();
        for (var number = 0; number < MoreThanTheBound; number++)
        {
            harness.Server.AddDomain(Filler(number));
        }

        var context = new RegistrarRegisterContext(
            NamecheapSamples.Connection(),
            Target,
            1,
            false,
            false,
            [],
            NamecheapSamples.Contact());

        var act = () => harness.Plugin.RegisterAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
        harness.Server.CountOf(NamecheapCommands.GetList).Should().Be(MaxPages);
        harness.Server.CountOf(NamecheapCommands.Create).Should().Be(0);
    }

    /// <summary>
    /// A transfer on the second page of the transfer list is found there, so it is not ordered again and the host keeps
    /// polling.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_FindsAnInProgressTransferOnTheSecondPage()
    {
        var harness = new NamecheapHarness();
        for (var number = 0; number < MoreThanOnePage; number++)
        {
            harness.Server.AddTransfer(Filler(number), "INPROGRESS");
        }

        harness.Server.AddTransfer(Target, "INPROGRESS");

        var result = await harness.Plugin.TransferAsync(TransferOfTarget(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RequiresPolling.Should().BeTrue();
        harness.Server.CountOf(NamecheapCommands.TransferGetList).Should().Be(2);
        harness.Server.CountOf(NamecheapCommands.TransferCreate).Should().Be(0);
    }

    /// <summary>
    /// A transfer list that goes on past the pages the plugin reads, with no exact match, throws and orders nothing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_WhenTheListOutgrowsTheBound_ThrowsAfterTheLastPage()
    {
        var harness = new NamecheapHarness();
        for (var number = 0; number < MoreThanTheBound; number++)
        {
            harness.Server.AddTransfer(Filler(number), "INPROGRESS");
        }

        var act = () => harness.Plugin.TransferAsync(TransferOfTarget(), CancellationToken.None);

        await act.Should().ThrowAsync<NamecheapUnexpectedReplyException>();
        harness.Server.CountOf(NamecheapCommands.TransferGetList).Should().Be(MaxPages);
        harness.Server.CountOf(NamecheapCommands.TransferCreate).Should().Be(0);
    }
}
