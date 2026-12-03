using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How the answer to the read of the balances is read.</summary>
public sealed class NamecheapBalanceReaderTests
{
    /// <summary>The command named in the exception.</summary>
    private const string Command = "namecheap.users.getBalances";

    /// <summary>Wraps a result in a <c>CommandResponse</c> element.</summary>
    /// <param name="attributes">The attributes of the result.</param>
    /// <returns>The element.</returns>
    private static XElement Response(string attributes)
    {
        return XElement.Parse($"<CommandResponse><UserGetBalancesResult {attributes} /></CommandResponse>");
    }

    /// <summary>The currency is normalised and the amount read with its thousands separator.</summary>
    [Fact]
    public void Read_ReadsTheAvailableAmount()
    {
        var balance = NamecheapBalanceReader.Read(Response("""Currency="usd" AvailableBalance="1,234.50" """), Command);

        balance.Should().Be(new NamecheapBalance("USD", 1234.50m));
    }

    /// <summary>A missing currency or amount is not read as zero funds.</summary>
    /// <param name="attributes">The attributes of the result.</param>
    [Theory]
    [InlineData("""AvailableBalance="5.00" """)]
    [InlineData("""Currency="USD" """)]
    [InlineData("""Currency="USD" AvailableBalance="n/a" """)]
    public void Read_WithoutAUsableAmount_Throws(string attributes)
    {
        var act = () => NamecheapBalanceReader.Read(Response(attributes), Command);

        act.Should().Throw<NamecheapUnexpectedReplyException>();
    }
}
