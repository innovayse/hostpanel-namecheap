using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>
/// How the envelope of a Namecheap answer is read, and that a body that is not one is never taken for a verdict.
/// </summary>
public sealed class NamecheapResponseReaderTests
{
    /// <summary>The command named in the exceptions.</summary>
    private const string Command = "namecheap.domains.check";

    /// <summary>An answer that says OK gives the result element, with or without the envelope namespace.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(
        """
        <ApiResponse xmlns="http://api.namecheap.com/xml.response" Status="OK">
        <CommandResponse><Thing A="1" /></CommandResponse></ApiResponse>
        """)]
    [InlineData("""<ApiResponse Status="ok"><CommandResponse><Thing A="1" /></CommandResponse></ApiResponse>""")]
    public void Read_GivesTheResultOfAnOkAnswer(string body)
    {
        var response = NamecheapResponseReader.Read(new StringReader(body), Command);

        response.ErrorNumber.Should().BeNull();
        response.CommandResponse.Child("thing").Attr("a").Should().Be("1");
    }

    /// <summary>An error answer gives its number and nothing of its sentence.</summary>
    [Fact]
    public void Read_GivesTheNumberOfAnErrorAnswer()
    {
        const string body = """
            <ApiResponse Status="ERROR"><Errors>
            <Error Number="3019166">Sentence about a domain</Error></Errors></ApiResponse>
            """;

        var response = NamecheapResponseReader.Read(new StringReader(body), Command);

        response.ErrorNumber.Should().Be("3019166");
        response.CommandResponse.Should().BeNull();
    }

    /// <summary>
    /// An error number that is not made of digits, or has none, is read as a number no list knows, so text cannot get
    /// into a log line.
    /// </summary>
    /// <param name="error">The error element.</param>
    [Theory]
    [InlineData("""<Error Number="12 injected">x</Error>""")]
    [InlineData("""<Error>x</Error>""")]
    [InlineData("""<Error Number="123456789012">x</Error>""")]
    public void Read_ReadsAnUnreadableErrorNumberAsUnknown(string error)
    {
        var response = NamecheapResponseReader.Read(
            new StringReader($"""<ApiResponse Status="ERROR"><Errors>{error}</Errors></ApiResponse>"""),
            Command);

        response.ErrorNumber.Should().Be("0");
    }

    /// <summary>A body that is not Namecheap's envelope is an unknown outcome.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not xml at all")]
    [InlineData("<html><body>Bad gateway</body></html>")]
    [InlineData("""<ApiResponse Status="MAYBE" />""")]
    [InlineData("""<ApiResponse />""")]
    public void Read_ThrowsForABodyThatIsNotTheEnvelope(string body)
    {
        var act = () => NamecheapResponseReader.Read(new StringReader(body), Command);

        var thrown = act.Should().Throw<NamecheapUnexpectedReplyException>().Which;

        thrown.Message.Should().Contain(Command).And.NotContain("Bad gateway");
    }

    /// <summary>A DTD is prohibited, so an entity cannot pull in anything.</summary>
    [Fact]
    public void Read_ProhibitsADocumentTypeDefinition()
    {
        const string body = """
            <?xml version="1.0"?>
            <!DOCTYPE ApiResponse [<!ENTITY secret SYSTEM "file:///etc/passwd">]>
            <ApiResponse Status="OK"><CommandResponse>&secret;</CommandResponse></ApiResponse>
            """;

        var act = () => NamecheapResponseReader.Read(new StringReader(body), Command);

        act.Should().Throw<NamecheapUnexpectedReplyException>();
    }

    /// <summary>
    /// A document longer than the limit is not read to its end: it is an unexpected reply, not a failure of the
    /// parser that escapes untyped.
    /// </summary>
    [Fact]
    public void Read_ThrowsForADocumentBeyondTheSizeLimit()
    {
        var text = new string('x', (int)NamecheapResponseLimit.Max);
        var body = $"""<ApiResponse Status="OK"><CommandResponse>{text}</CommandResponse></ApiResponse>""";

        var act = () => NamecheapResponseReader.Read(new StringReader(body), Command);

        act.Should().Throw<NamecheapUnexpectedReplyException>();
    }
}
