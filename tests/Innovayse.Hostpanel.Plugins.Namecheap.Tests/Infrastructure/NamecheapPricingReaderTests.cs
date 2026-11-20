using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>
/// How the price list is read: the price of a period is the years times the price of a year plus its fee, nothing is
/// rounded, and a price that cannot be read stops the list instead of leaving a hole in it.
/// </summary>
public sealed class NamecheapPricingReaderTests
{
    /// <summary>The command named in the exceptions.</summary>
    private const string Command = "namecheap.users.getPricing";

    /// <summary>Builds the answer around the product types.</summary>
    /// <param name="types">The XML of the product types.</param>
    /// <returns>The <c>CommandResponse</c> element.</returns>
    private static XElement Response(string types)
    {
        return XElement.Parse($"<CommandResponse><UserGetPricingResult>{types}</UserGetPricingResult></CommandResponse>");
    }

    /// <summary>Builds a price list of one domain product type with one category.</summary>
    /// <param name="category">The category name.</param>
    /// <param name="product">The product element with its prices.</param>
    /// <returns>The <c>CommandResponse</c> element.</returns>
    private static XElement Domains(string category, string product)
    {
        return Response($"""<ProductType Name="domains"><ProductCategory Name="{category}">{product}</ProductCategory></ProductType>""");
    }

    /// <summary>
    /// The price of a period is the years times the price of a year plus its fee, read exactly, for each category.
    /// </summary>
    [Fact]
    public void Read_PricesAPeriodAsYearsTimesThePriceOfAYearPlusItsFee()
    {
        var response = Response(
            """
            <ProductType Name="domains">
              <ProductCategory Name="register"><Product Name=".COM">
                <Price Duration="1" DurationType="YEAR" Price="10.50" AdditionalCost="0.18" Currency="usd"/>
                <Price Duration="2" DurationType="YEAR" Price="10.50" AdditionalCost="0.18" Currency="usd"/>
              </Product></ProductCategory>
              <ProductCategory Name="transfer"><Product Name="com">
                <Price Duration="1" DurationType="YEAR" Price="9" Currency="USD"/>
              </Product></ProductCategory>
              <ProductCategory Name="renew"><Product Name="com">
                <Price Duration="3" DurationType="YEAR" Price="12.345" AdditionalCost="" Currency="USD"/>
              </Product></ProductCategory>
              <ProductCategory Name="reactivate"><Product Name="com">
                <Price Duration="1" DurationType="YEAR" Price="99" Currency="USD"/>
              </Product></ProductCategory>
            </ProductType>
            <ProductType Name="ssl"><ProductCategory Name="register"><Product Name="positive">
              <Price Duration="1" DurationType="YEAR" Price="5" Currency="USD"/>
            </Product></ProductCategory></ProductType>
            """);

        var pricing = NamecheapPricingReader.Read(response, Command);

        var com = pricing.Should().ContainSingle().Which;
        com.Tld.Should().Be("com");
        com.Currency.Should().Be("USD");
        com.Register.Should().BeEquivalentTo(new Dictionary<int, decimal> { [1] = 10.68m, [2] = 21.36m });
        com.Transfer.Should().BeEquivalentTo(new Dictionary<int, decimal> { [1] = 9m });
        com.Renew.Should().BeEquivalentTo(new Dictionary<int, decimal> { [3] = 37.035m });
    }

    /// <summary>Top level domains are listed in order, and a product with no name is skipped.</summary>
    [Fact]
    public void Read_ListsTheTopLevelDomainsInOrder_AndSkipsAProductWithoutAName()
    {
        var response = Domains(
            "register",
            """
            <Product Name="net"><Price Duration="1" DurationType="YEAR" Price="1" Currency="USD"/></Product>
            <Product Name=" "><Price Duration="1" DurationType="YEAR" Price="1" Currency="USD"/></Product>
            <Product Name="app"><Price Duration="1" DurationType="YEAR" Price="2" Currency="USD"/></Product>
            """);

        NamecheapPricingReader.Read(response, Command).Select(pricing => pricing.Tld).Should().Equal("app", "net");
    }

    /// <summary>A period not counted in years, and a period with no amount, is not sold and is skipped.</summary>
    [Fact]
    public void Read_SkipsAPeriodThatIsNotSoldInYears()
    {
        var response = Domains(
            "register",
            """
            <Product Name="com">
              <Price Duration="1" DurationType="MONTH" Price="1" Currency="USD"/>
              <Price Duration="1" DurationType="YEAR" Price="" Currency="USD"/>
              <Price Duration="1" DurationType="YEAR" Currency="USD"/>
              <Price Duration="5" DurationType="YEAR" Price="3" Currency="USD"/>
            </Product>
            """);

        var pricing = NamecheapPricingReader.Read(response, Command);

        pricing.Should().ContainSingle().Which.Register.Should().BeEquivalentTo(new Dictionary<int, decimal> { [5] = 15m });
    }

    /// <summary>An answer with no result throws.</summary>
    [Fact]
    public void Read_WithoutAResult_Throws()
    {
        var act = () => NamecheapPricingReader.Read(XElement.Parse("<CommandResponse/>"), Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>A duration, an amount, a fee or a currency that cannot be read stops the whole list.</summary>
    /// <param name="price">The price element.</param>
    [Theory]
    [InlineData("""<Price Duration="x" DurationType="YEAR" Price="1" Currency="USD"/>""")]
    [InlineData("""<Price DurationType="YEAR" Price="1" Currency="USD"/>""")]
    [InlineData("""<Price Duration="1" DurationType="YEAR" Price="cheap" Currency="USD"/>""")]
    [InlineData("""<Price Duration="1" DurationType="YEAR" Price="1" AdditionalCost="much" Currency="USD"/>""")]
    [InlineData("""<Price Duration="1" DurationType="YEAR" Price="1"/>""")]
    public void Read_WithAPriceThatCannotBeRead_Throws(string price)
    {
        var response = Domains("register", $"""<Product Name="com">{price}</Product>""");

        var act = () => NamecheapPricingReader.Read(response, Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }

    /// <summary>One top level domain quoted in two currencies stops the list.</summary>
    [Fact]
    public void Read_WithTwoCurrenciesForOneTopLevelDomain_Throws()
    {
        var response = Domains(
            "register",
            """
            <Product Name="com">
              <Price Duration="1" DurationType="YEAR" Price="1" Currency="USD"/>
              <Price Duration="2" DurationType="YEAR" Price="1" Currency="EUR"/>
            </Product>
            """);

        var act = () => NamecheapPricingReader.Read(response, Command);

        act.Should().ThrowExactly<NamecheapUnexpectedReplyException>();
    }
}
