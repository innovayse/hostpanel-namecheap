using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>
/// What a parsed answer means: a refusal, a change that is confirmed or not, and the last page of a list. Only error
/// numbers and command names are logged, never Namecheap's own sentence.
/// </summary>
public sealed class NamecheapAnswersTests
{
    /// <summary>The command named in the exceptions.</summary>
    private const string Command = "namecheap.domains.create";

    /// <summary>The result element the sample answers carry.</summary>
    private const string Result = "DomainCreateResult";

    /// <summary>The attribute that confirms the sample result.</summary>
    private const string Confirm = "Registered";

    /// <summary>Builds an answer whose command response holds one result element.</summary>
    /// <param name="attributes">The attributes of the result element.</param>
    /// <returns>The answer.</returns>
    private static NamecheapResponse Answer(string attributes)
    {
        var body = XElement.Parse($"<CommandResponse><{Result} {attributes}/></CommandResponse>");
        return new NamecheapResponse(null, body);
    }

    /// <summary>An answer that carries no error number is no refusal and nothing is logged.</summary>
    [Fact]
    public void RefusalOf_WithoutAnErrorNumber_IsNull()
    {
        var log = new CapturingLogger<NamecheapAnswers>();

        new NamecheapAnswers(log).RefusalOf(Answer("Registered=\"true\""), Command).Should().BeNull();

        log.Messages.Should().BeEmpty();
    }

    /// <summary>A listed error number is the refusal it stands for, and the log names the number and the command.</summary>
    [Fact]
    public void RefusalOf_WithAListedNumber_IsTheRefusal_AndLogsOnlyTheNumber()
    {
        var log = new CapturingLogger<NamecheapAnswers>();
        var response = new NamecheapResponse("2019166", null);

        var failure = new NamecheapAnswers(log).RefusalOf(response, Command);

        failure.Should().Be(NamecheapFailure.NotFound);
        log.Messages.Should().ContainSingle().Which.Should().Contain("2019166").And.Contain(Command);
    }

    /// <summary>An error number that is not listed throws, so what became of the command is never guessed.</summary>
    [Fact]
    public void RefusalOf_WithAnUnlistedNumber_Throws()
    {
        var answers = new NamecheapAnswers(new CapturingLogger<NamecheapAnswers>());

        var act = () => answers.RefusalOf(new NamecheapResponse("9999999", null), Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A result whose confirming attribute is true is returned.</summary>
    [Fact]
    public void Confirmed_WithTheAttributeTrue_ReturnsTheResult()
    {
        var result = NamecheapAnswers.Confirmed(Answer("Registered=\"true\""), Result, Confirm, Command);

        result.Name.LocalName.Should().Be(Result);
    }

    /// <summary>An OK envelope without the confirmation, or without the result, is not proof and throws.</summary>
    /// <param name="attributes">The attributes of the result element.</param>
    [Theory]
    [InlineData("Registered=\"false\"")]
    [InlineData("Other=\"true\"")]
    public void Confirmed_WithoutTheConfirmation_Throws(string attributes)
    {
        var act = () => NamecheapAnswers.Confirmed(Answer(attributes), Result, Confirm, Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>An answer with no result element does not confirm.</summary>
    [Fact]
    public void Confirmed_WithoutTheResult_Throws()
    {
        var response = new NamecheapResponse(null, XElement.Parse("<CommandResponse/>"));

        var act = () => NamecheapAnswers.Confirmed(response, Result, Confirm, Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>
    /// A page is the last when it is empty, when the pages so far cover the size reported, or, with no size reported,
    /// when it is not full.
    /// </summary>
    /// <param name="items">How many entries the page holds.</param>
    /// <param name="total">The size Namecheap reported, or <see langword="null"/>.</param>
    /// <param name="page">The page number.</param>
    /// <param name="expected">Whether the page is the last.</param>
    [Theory]
    [InlineData(0, null, 1, true)]
    [InlineData(0, 500, 1, true)]
    [InlineData(100, 100, 1, true)]
    [InlineData(100, 250, 1, false)]
    [InlineData(50, 250, 3, true)]
    [InlineData(100, null, 1, false)]
    [InlineData(99, null, 1, true)]
    public void IsLastPage_FollowsTheSizeOrTheFillOfThePage(int items, int? total, int page, bool expected)
    {
        var listing = new NamecheapPage<string>(Enumerable.Repeat("name", items).ToList(), total);

        NamecheapAnswers.IsLastPage(listing, page, 100).Should().Be(expected);
    }
}
