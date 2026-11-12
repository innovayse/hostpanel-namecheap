using System.Globalization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>
/// Reads the price list. Namecheap quotes a price for one year, with the fee that goes with it, under every duration of
/// a product, while the SDK wants the price of the whole period. So the price of a period is the years times the price
/// of a year plus its fee. A price is read with the invariant culture into a <see cref="decimal"/>: nothing is rounded,
/// converted or defaulted. A price that cannot be read stops the whole list instead of being skipped, because a list
/// with a hole in it would be taken for the truth.
/// </summary>
internal static class NamecheapPricingReader
{
    /// <summary>The element of the price list answer.</summary>
    private const string PricingResult = "UserGetPricingResult";

    /// <summary>The product type of domains, as an answer names it (a request names it <c>DOMAIN</c>).</summary>
    private const string DomainProductType = "domains";

    /// <summary>The category of registrations.</summary>
    private const string RegisterCategory = "register";

    /// <summary>The category of incoming transfers.</summary>
    private const string TransferCategory = "transfer";

    /// <summary>The category of renewals.</summary>
    private const string RenewCategory = "renew";

    /// <summary>The element of a product type.</summary>
    private const string ProductTypeName = "ProductType";

    /// <summary>The element of a product category.</summary>
    private const string ProductCategoryName = "ProductCategory";

    /// <summary>The element of a product, a top level domain.</summary>
    private const string ProductName = "Product";

    /// <summary>The element of the price of one duration.</summary>
    private const string PriceName = "Price";

    /// <summary>The duration type of a period counted in years.</summary>
    private const string YearDuration = "YEAR";

    /// <summary>Reads the price of every top level domain.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>One entry per top level domain with at least one price, in lower case without a leading dot.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer holds no result, or a duration, a price, a fee or a currency is missing or unreadable, or one top
    /// level domain is priced in two currencies.
    /// </exception>
    public static IReadOnlyList<RegistrarTldPricing> Read(XElement? response, string command)
    {
        var result = response.Child(PricingResult) ?? throw new NamecheapUnexpectedReplyException(command);
        var currencies = new Dictionary<string, string>(StringComparer.Ordinal);
        var register = new Dictionary<string, Dictionary<int, decimal>>(StringComparer.Ordinal);
        var transfer = new Dictionary<string, Dictionary<int, decimal>>(StringComparer.Ordinal);
        var renew = new Dictionary<string, Dictionary<int, decimal>>(StringComparer.Ordinal);

        var domainTypes = result.Children(ProductTypeName).Where(
            entry => string.Equals(
                entry.Attr(NamecheapAttributes.Name),
                DomainProductType,
                StringComparison.OrdinalIgnoreCase));
        foreach (var type in domainTypes)
        {
            foreach (var category in type.Children(ProductCategoryName))
            {
                var target = TargetOf(category.Attr(NamecheapAttributes.Name), register, transfer, renew);
                if (target is null)
                {
                    continue;
                }

                foreach (var product in category.Children(ProductName))
                {
                    ReadProduct(product, target, currencies, command);
                }
            }
        }

        return currencies.Keys
            .OrderBy(tld => tld, StringComparer.Ordinal)
            .Select(tld => new RegistrarTldPricing(
                tld,
                currencies[tld],
                PeriodsOf(register, tld),
                PeriodsOf(transfer, tld),
                PeriodsOf(renew, tld)))
            .ToList();
    }

    /// <summary>Gets the prices of one top level domain from a table.</summary>
    /// <param name="table">The table of a category.</param>
    /// <param name="tld">The top level domain.</param>
    /// <returns>The price by number of years; empty when the category has no price for it.</returns>
    private static IReadOnlyDictionary<int, decimal> PeriodsOf(
        Dictionary<string, Dictionary<int, decimal>> table,
        string tld)
    {
        return table.TryGetValue(tld, out var periods) ? periods : new Dictionary<int, decimal>();
    }

    /// <summary>Picks the table a category of the price list fills.</summary>
    /// <param name="category">The category name.</param>
    /// <param name="register">The registration prices.</param>
    /// <param name="transfer">The transfer prices.</param>
    /// <param name="renew">The renewal prices.</param>
    /// <returns>The table, or <see langword="null"/> for a category the SDK has no prices for.</returns>
    private static Dictionary<string, Dictionary<int, decimal>>? TargetOf(
        string? category,
        Dictionary<string, Dictionary<int, decimal>> register,
        Dictionary<string, Dictionary<int, decimal>> transfer,
        Dictionary<string, Dictionary<int, decimal>> renew)
    {
        return category?.Trim().ToLowerInvariant() switch
        {
            RegisterCategory => register,
            TransferCategory => transfer,
            RenewCategory => renew,
            _ => null,
        };
    }

    /// <summary>Reads the prices of one top level domain into a table.</summary>
    /// <param name="product">The product element.</param>
    /// <param name="target">The table of the category.</param>
    /// <param name="currencies">The currency of each top level domain, filled as prices are read.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// A duration, a price, a fee or a currency cannot be read, or one top level domain is quoted in two currencies.
    /// </exception>
    private static void ReadProduct(
        XElement product,
        Dictionary<string, Dictionary<int, decimal>> target,
        Dictionary<string, string> currencies,
        string command)
    {
        var tld = product.Attr(NamecheapAttributes.Name)?.Trim().TrimStart('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(tld))
        {
            return;
        }

        foreach (var price in product.Children(PriceName))
        {
            // Only periods counted in years can be sold; a price with no amount means the period is not sold.
            var amountText = price.Attr(NamecheapAttributes.Price);
            if (!string.Equals(
                    price.Attr(NamecheapAttributes.DurationType),
                    YearDuration,
                    StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(amountText))
            {
                continue;
            }

            var years = NamecheapXml.ToInt(price.Attr(NamecheapAttributes.Duration))
                ?? throw new NamecheapUnexpectedReplyException(command);
            var yearly = ReadAmount(amountText, command);

            // The fee is not in the published description but is in the answers; a price without one has none.
            var fee = price.Attr(NamecheapAttributes.AdditionalCost) is { } feeText && feeText.Length > 0
                ? ReadAmount(feeText, command)
                : 0m;

            var currency = price.Attr(NamecheapAttributes.Currency)?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(currency)
                || (currencies.TryGetValue(tld, out var known) && known != currency))
            {
                throw new NamecheapUnexpectedReplyException(command);
            }

            currencies[tld] = currency;
            if (!target.TryGetValue(tld, out var periods))
            {
                periods = new Dictionary<int, decimal>();
                target[tld] = periods;
            }

            periods[years] = years * (yearly + fee);
        }
    }

    /// <summary>Reads an amount of money exactly as written.</summary>
    /// <param name="text">The text of the attribute.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The amount.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The text is not a number.</exception>
    private static decimal ReadAmount(string text, string command)
    {
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
            ? amount
            : throw new NamecheapUnexpectedReplyException(command);
    }
}
