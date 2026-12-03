using System.Globalization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>Reads the answers about domains: availability, the domain list, one domain and the transfer list.</summary>
internal static class NamecheapDomainReader
{
    /// <summary>The element of an availability answer.</summary>
    private const string CheckResult = "DomainCheckResult";

    /// <summary>The element of the domain list.</summary>
    private const string ListResult = "DomainGetListResult";

    /// <summary>The element of one domain in the list.</summary>
    private const string ListEntry = "Domain";

    /// <summary>The element of the information about one domain.</summary>
    private const string InfoResult = "DomainGetInfoResult";

    /// <summary>The element of the transfer list.</summary>
    private const string TransferListResult = "TransferGetListResult";

    /// <summary>The element of one transfer in the list.</summary>
    private const string TransferEntry = "Transfer";

    /// <summary>The element that holds the paging of a list.</summary>
    private const string Paging = "Paging";

    /// <summary>The element that holds the size of a list.</summary>
    private const string TotalItems = "TotalItems";

    /// <summary>The element that holds the dates of a domain.</summary>
    private const string DomainDetails = "DomainDetails";

    /// <summary>The element that holds the privacy subscription of a domain.</summary>
    private const string Whoisguard = "Whoisguard";

    /// <summary>The element that holds the id of the privacy subscription.</summary>
    private const string WhoisguardIdName = "ID";

    /// <summary>The element that holds the creation date.</summary>
    private const string CreatedDate = "CreatedDate";

    /// <summary>The element that holds the expiry date.</summary>
    private const string ExpiredDate = "ExpiredDate";

    /// <summary>The id Namecheap gives a domain that has no privacy subscription.</summary>
    private const string NoSubscriptionId = "0";

    /// <summary>
    /// The currency of the premium prices of a check answer: Namecheap quotes them in US dollars whatever the currency
    /// of the account (verify against the vendor docs).
    /// </summary>
    private const string PremiumCurrency = "USD";

    /// <summary>Reads the answer to an availability check.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="domainName">The name that was asked about.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>
    /// Available when Namecheap says so and the check reported no error. A premium name is available with the reason
    /// <see cref="RegistrarAvailabilityReason.Premium"/> and its price, or not available when no price came with it. A
    /// name that cannot be offered carries the reason the entry gives.
    /// </returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer holds no result for the name, or the result does not say whether it is available.
    /// </exception>
    public static RegistrarAvailability ReadAvailability(XElement? response, string domainName, string command)
    {
        var result = response.Children(CheckResult)
            .FirstOrDefault(
                entry => string.Equals(
                    entry.Attr(NamecheapAttributes.Domain),
                    domainName,
                    StringComparison.OrdinalIgnoreCase))
            ?? throw new NamecheapUnexpectedReplyException(command);

        var available = result.Attr(NamecheapAttributes.Available)
            ?? throw new NamecheapUnexpectedReplyException(command);
        var errorNumber = result.Attr(NamecheapAttributes.ErrorNo);
        var failed = !string.IsNullOrEmpty(errorNumber) && NamecheapXml.ToInt(errorNumber) != 0;
        if (failed)
        {
            // An error number on the entry is the registrar's reason the name cannot be offered.
            var reason = NamecheapFailures.Classify(errorNumber!) == NamecheapFailure.TldNotSupported
                ? RegistrarAvailabilityReason.TldNotSupported
                : RegistrarAvailabilityReason.Other;
            return new RegistrarAvailability(false) { Reason = reason };
        }

        if (!NamecheapXml.IsTrue(available))
        {
            return new RegistrarAvailability(false) { Reason = RegistrarAvailabilityReason.Registered };
        }

        if (!NamecheapXml.IsTrue(result.Attr(NamecheapAttributes.IsPremiumName)))
        {
            return new RegistrarAvailability(true);
        }

        // A premium name is offered only with the price the registrar quotes; without it nothing can be ordered.
        var register = ReadPrice(result.Attr(NamecheapAttributes.PremiumRegistrationPrice));
        if (register is null)
        {
            return new RegistrarAvailability(false) { Reason = RegistrarAvailabilityReason.Other };
        }

        return new RegistrarAvailability(true)
        {
            Reason = RegistrarAvailabilityReason.Premium,
            PremiumPrice = new RegistrarPremiumPrice(
                PremiumCurrency,
                register.Value,
                ReadPrice(result.Attr(NamecheapAttributes.PremiumRenewalPrice))),
        };
    }

    /// <summary>Reads a price that Namecheap prints as plain decimal text.</summary>
    /// <param name="text">The attribute text, or <see langword="null"/>.</param>
    /// <returns>The price, or <see langword="null"/> when it is missing, unreadable or not above zero.</returns>
    private static decimal? ReadPrice(string? text)
    {
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) && price > 0
            ? price
            : null;
    }

    /// <summary>Reads a page of the domain list.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The domains of the page and the size of the whole list.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no list.</exception>
    public static NamecheapPage<NamecheapDomainSummary> ReadList(XElement? response, string command)
    {
        var list = response.Child(ListResult) ?? throw new NamecheapUnexpectedReplyException(command);
        var domains = list.Children(ListEntry)
            .Select(entry => new NamecheapDomainSummary(
                entry.Attr(NamecheapAttributes.Name) ?? string.Empty,
                NamecheapDates.Parse(entry.Attr(NamecheapAttributes.Expires)),
                NamecheapXml.IsTrue(entry.Attr(NamecheapAttributes.IsLocked)),
                NamecheapXml.IsTrue(entry.Attr(NamecheapAttributes.IsOurDns)),
                NamecheapXml.IsTrue(entry.Attr(NamecheapAttributes.IsExpired))))
            .Where(summary => summary.Name.Length > 0)
            .ToList();

        return new NamecheapPage<NamecheapDomainSummary>(
            domains,
            NamecheapXml.ToInt(response.Child(Paging).Child(TotalItems).Text()));
    }

    /// <summary>Reads the information about one domain.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The information.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no domain.</exception>
    public static NamecheapDomainInfo ReadInfo(XElement? response, string command)
    {
        var info = response.Child(InfoResult) ?? throw new NamecheapUnexpectedReplyException(command);
        var details = info.Child(DomainDetails);
        var guard = info.Child(Whoisguard);
        var privacyId = guard.Child(WhoisguardIdName).Text();

        var hasSubscription = privacyId.Length > 0 && privacyId != NoSubscriptionId;
        var privacy = !hasSubscription
            ? NamecheapPrivacy.NotPresent
            : NamecheapXml.IsTrue(guard.Attr(NamecheapAttributes.Enabled))
                ? NamecheapPrivacy.Enabled
                : NamecheapPrivacy.Disabled;

        return new NamecheapDomainInfo(
            NamecheapDates.Parse(details.Child(CreatedDate).Text()),
            NamecheapDates.Parse(details.Child(ExpiredDate).Text()),
            privacy,
            hasSubscription ? privacyId : null);
    }

    /// <summary>Reads the expiry out of the answer to a renewal.</summary>
    /// <param name="result">The renewal result element.</param>
    /// <returns>The expiry, or <see langword="null"/> when the answer holds none.</returns>
    public static DateTimeOffset? ReadRenewedExpiry(XElement result)
    {
        return NamecheapDates.Parse(result.Child(DomainDetails).Child(ExpiredDate).Text());
    }

    /// <summary>Reads a page of the transfer list.</summary>
    /// <param name="response">The <c>CommandResponse</c> element.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The names of the transfers of the page and the size of the whole list.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The answer holds no list.</exception>
    public static NamecheapPage<string> ReadTransfers(XElement? response, string command)
    {
        var list = response.Child(TransferListResult) ?? throw new NamecheapUnexpectedReplyException(command);
        var names = list.Children(TransferEntry)
            .Select(entry => entry.Attr(NamecheapAttributes.DomainName) ?? string.Empty)
            .Where(name => name.Length > 0)
            .ToList();

        return new NamecheapPage<string>(names, NamecheapXml.ToInt(response.Child(Paging).Child(TotalItems).Text()));
    }
}
