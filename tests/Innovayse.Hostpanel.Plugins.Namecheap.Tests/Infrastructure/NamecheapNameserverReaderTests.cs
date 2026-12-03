using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How the answer to the read of a child nameserver is read.</summary>
public sealed class NamecheapNameserverReaderTests
{
    /// <summary>The command named in the exception.</summary>
    private const string Command = "namecheap.domains.ns.getInfo";

    /// <summary>Wraps a result in a <c>CommandResponse</c> element.</summary>
    /// <param name="result">The result markup.</param>
    /// <returns>The element.</returns>
    private static XElement Response(string result)
    {
        return XElement.Parse($"<CommandResponse>{result}</CommandResponse>");
    }

    /// <summary>The address is read from the attribute or from an element below the result.</summary>
    /// <param name="result">The result markup.</param>
    [Theory]
    [InlineData("""<DomainNSInfoResult Domain="example.com" Nameserver="ns1.example.com" IP="192.0.2.53" />""")]
    [InlineData("""<DomainNSInfoResult Domain="example.com"><NameserverIPList><IP>192.0.2.53</IP></NameserverIPList></DomainNSInfoResult>""")]
    public void ReadInfo_ReadsTheAddress(string result)
    {
        var server = NamecheapNameserverReader.ReadInfo(Response(result), "ns1.example.com", Command);

        server.Addresses.Should().Equal("192.0.2.53");
    }

    /// <summary>An answer without the result element is not read as a nameserver.</summary>
    [Fact]
    public void ReadInfo_WithoutAResult_Throws()
    {
        var act = () => NamecheapNameserverReader.ReadInfo(Response(string.Empty), "ns1.example.com", Command);

        act.Should().Throw<NamecheapUnexpectedReplyException>();
    }
}
