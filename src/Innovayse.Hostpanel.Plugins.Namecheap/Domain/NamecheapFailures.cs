using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// The one place an error number of Namecheap is turned into a <see cref="NamecheapFailure"/>. Only a number that is
/// listed here is a refusal. Any other number, such as the "unknown exceptions" and the errors of Namecheap's upstream
/// registry, says nothing about whether the command was carried out, so the caller treats it as an unknown outcome.
/// </summary>
/// <remarks>
/// The table has no command in it, so a number is listed only when it means the same on every command that can answer
/// it. Namecheap's documentation gives <c>2030166</c> and <c>4011103</c> different meanings on different commands, so
/// they are left out on purpose: each stays an unknown outcome, which fails closed (the call throws and the host
/// retries) instead of refunding a purchase on a guess.
/// </remarks>
public static class NamecheapFailures
{
    /// <summary>The error numbers that are refusals, each with the same meaning on every command.</summary>
    private static readonly Dictionary<string, NamecheapFailure> Known = new(StringComparer.Ordinal)
    {
        // The domain is not in the account.
        ["2019166"] = NamecheapFailure.NotFound,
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

        // The user or the key is unknown, locked or not allowed from the calling address, or the order cannot be
        // charged to the account.
        ["1010101"] = NamecheapFailure.AccessDenied,
        ["1011102"] = NamecheapFailure.AccessDenied,
        ["1017150"] = NamecheapFailure.AccessDenied,
        ["1019103"] = NamecheapFailure.AccessDenied,
        ["2033409"] = NamecheapFailure.AccessDenied,
    };

    /// <summary>Classifies an error number.</summary>
    /// <param name="errorNumber">The number Namecheap answered.</param>
    /// <returns>
    /// The failure, or <see langword="null"/> for a number the plugin does not list as a refusal.
    /// </returns>
    public static NamecheapFailure? Classify(string errorNumber)
    {
        return Known.TryGetValue(errorNumber, out var failure) ? failure : null;
    }
}
