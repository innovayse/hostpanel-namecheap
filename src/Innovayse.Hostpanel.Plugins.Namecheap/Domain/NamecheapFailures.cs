using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// The one place an error number of Namecheap is turned into a <see cref="NamecheapFailure"/>. The numbers come from
/// Namecheap's published error list. The list reuses 2019166 for "domain not found" on every command except a purchase,
/// where the host that this plugin was moved out of read it as too little balance; that reading is kept for purchases.
/// </summary>
public static class NamecheapFailures
{
    /// <summary>The number that means "domain not found" for a query and "insufficient funds" for a purchase.</summary>
    private const string AmbiguousNumber = "2019166";

    /// <summary>The prefix of every authentication error number (the unknown or locked user, key or address).</summary>
    private const string AuthenticationPrefix = "10";

    /// <summary>The length of an error number.</summary>
    private const int NumberLength = 7;

    /// <summary>The error numbers with one meaning on every command.</summary>
    private static readonly Dictionary<string, NamecheapFailure> Known = new(StringComparer.Ordinal)
    {
        // The domain is not in the account.
        ["2016166"] = NamecheapFailure.NotFound,
        ["3016166"] = NamecheapFailure.NotFound,
        ["3019510"] = NamecheapFailure.NotFound,

        // The name is not available to register.
        ["3019166"] = NamecheapFailure.DomainUnavailable,
        ["4019166"] = NamecheapFailure.DomainUnavailable,

        // The top level domain is not offered through the API.
        ["2030280"] = NamecheapFailure.TldNotSupported,
        ["2011280"] = NamecheapFailure.TldNotSupported,

        // A contact detail is missing or malformed.
        ["2015182"] = NamecheapFailure.ContactInvalid,
        ["2010323"] = NamecheapFailure.ContactInvalid,
        ["2010324"] = NamecheapFailure.ContactInvalid,
        ["2010325"] = NamecheapFailure.ContactInvalid,
        ["2010326"] = NamecheapFailure.ContactInvalid,
        ["2010327"] = NamecheapFailure.ContactInvalid,
        ["2011322"] = NamecheapFailure.ContactInvalid,

        // A nameserver is not valid.
        ["2011168"] = NamecheapFailure.NameserverInvalid,
        ["3011288"] = NamecheapFailure.NameserverInvalid,

        // The zone cannot take more records.
        ["3013288"] = NamecheapFailure.DnsRecordInvalid,

        // The account may not edit the domain, or the order cannot be charged to it.
        ["2030166"] = NamecheapFailure.AccessDenied,
        ["2033409"] = NamecheapFailure.AccessDenied,
    };

    /// <summary>
    /// Tells whether an error number is one of the authentication errors that every command can answer.
    /// </summary>
    /// <param name="errorNumber">The error number.</param>
    /// <returns>
    /// <see langword="true"/> for an unknown or locked user, a bad key or an address that is not allowed.
    /// </returns>
    public static bool IsAuthentication(string errorNumber)
    {
        return errorNumber.Length == NumberLength && errorNumber.StartsWith(
            AuthenticationPrefix,
            StringComparison.Ordinal);
    }

    /// <summary>Classifies an error number.</summary>
    /// <param name="errorNumber">The number Namecheap answered.</param>
    /// <param name="kind">Whether the command bought something.</param>
    /// <returns>The failure; <see cref="NamecheapFailure.Other"/> for a number the plugin does not know.</returns>
    public static NamecheapFailure Classify(string errorNumber, NamecheapCommandKind kind)
    {
        if (errorNumber == AmbiguousNumber)
        {
            return kind == NamecheapCommandKind.Purchase
                ? NamecheapFailure.InsufficientFunds
                : NamecheapFailure.NotFound;
        }

        if (IsAuthentication(errorNumber))
        {
            return NamecheapFailure.AccessDenied;
        }

        return Known.TryGetValue(errorNumber, out var failure) ? failure : NamecheapFailure.Other;
    }
}
