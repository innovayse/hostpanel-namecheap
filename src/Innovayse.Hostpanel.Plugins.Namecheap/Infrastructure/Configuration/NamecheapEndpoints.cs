namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>
/// The addresses of the Namecheap XML API, and the rule that picks the one an account is sent to. A saved address is
/// only used when it is safe, and test mode never reaches the live API.
/// </summary>
internal static class NamecheapEndpoints
{
    /// <summary>The live API address.</summary>
    public const string Live = "https://api.namecheap.com/xml.response";

    /// <summary>The sandbox API address: calls to it register no real domain and spend no money.</summary>
    public const string Sandbox = "https://api.sandbox.namecheap.com/xml.response";

    /// <summary>The host name of the live API, which a connection in test mode must never reach.</summary>
    private const string LiveHost = "api.namecheap.com";

    /// <summary>
    /// Picks the API address: the saved one when it is safe, otherwise the live or the sandbox default.
    /// </summary>
    /// <param name="apiUrl">The saved address, or <see langword="null"/>.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>
    /// The address, or <see langword="null"/> when the saved one is not https, carries user information, a query or a
    /// fragment, or is the live API in test mode.
    /// </returns>
    public static string? Resolve(string? apiUrl, bool testMode)
    {
        if (string.IsNullOrWhiteSpace(apiUrl))
        {
            return testMode ? Sandbox : Live;
        }

        if (!Uri.TryCreate(apiUrl.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0)
        {
            return null;
        }

        if (testMode && string.Equals(uri.Host, LiveHost, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }
}
