using System.Globalization;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>Reads the answer to the read of the balances.</summary>
internal static class NamecheapBalanceReader
{
    /// <summary>Reads the balance that is free to spend.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The balance.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer has no currency or no readable amount.</exception>
    public static NamecheapBalance Read(XElement? response, string command)
    {
        var result = response.Child(NamecheapResults.Balances) ?? throw new NamecheapUnexpectedReplyException(command);
        var currency = result.Attr(NamecheapAttributes.Currency);
        // Namecheap prints amounts with a thousands separator ("1,234.50"), so the group separator is allowed.
        if (string.IsNullOrWhiteSpace(currency)
            || !decimal.TryParse(
                result.Attr(NamecheapAttributes.AvailableBalance),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var available))
        {
            throw new NamecheapUnexpectedReplyException(command);
        }

        return new NamecheapBalance(currency.Trim().ToUpperInvariant(), available);
    }
}
