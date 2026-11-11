using System.Text;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>The Namecheap account a command runs against, checked and ready to use.</summary>
/// <param name="ApiUser">The API user name of the account. Printed masked, it can be an e-mail address.</param>
/// <param name="ApiKey">The API key. Secret.</param>
/// <param name="ClientIp">
/// The address Namecheap has allow-listed for the account, or an empty text when none is saved.
/// </param>
/// <param name="Endpoint">The absolute https address of the API, without a query.</param>
public sealed record NamecheapConnection(string ApiUser, string ApiKey, string ClientIp, string Endpoint)
{
    /// <summary>The mask printed instead of a secret.</summary>
    private const string Mask = "***";

    /// <summary>
    /// Builds the connection from what the host saved. A connection that cannot be used is refused here, so no command
    /// is sent with half an account and none reaches the live API in test mode.
    /// </summary>
    /// <param name="connection">The account as the host hands it over.</param>
    /// <returns>
    /// The connection, or <see langword="null"/> when the user, the key or the address is missing or not usable.
    /// </returns>
    public static NamecheapConnection? TryCreate(RegistrarConnection connection)
    {
        if (string.IsNullOrWhiteSpace(connection.AccountName) || string.IsNullOrWhiteSpace(connection.ApiKey))
        {
            return null;
        }

        var endpoint = ResolveEndpoint(connection.ApiUrl, connection.TestMode);
        if (endpoint is null)
        {
            return null;
        }

        return new NamecheapConnection(
            connection.AccountName.Trim(),
            connection.ApiKey.Trim(),
            connection.ClientIp?.Trim() ?? string.Empty,
            endpoint);
    }

    /// <summary>
    /// Picks the API address: the saved one when it is safe, otherwise the live or the sandbox default.
    /// </summary>
    /// <param name="apiUrl">The saved address, or <see langword="null"/>.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>
    /// The address, or <see langword="null"/> when the saved one is not https, carries user information, a query or a
    /// fragment, or is the live API in test mode.
    /// </returns>
    private static string? ResolveEndpoint(string? apiUrl, bool testMode)
    {
        if (string.IsNullOrWhiteSpace(apiUrl))
        {
            return testMode ? NamecheapEndpoints.Sandbox : NamecheapEndpoints.Live;
        }

        if (!Uri.TryCreate(apiUrl.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0)
        {
            return null;
        }

        if (testMode && string.Equals(uri.Host, NamecheapEndpoints.LiveHost, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }

    /// <summary>
    /// Prints the record without its secret members, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("ApiUser = ").Append(Mask);
        builder.Append(", ApiKey = ").Append(Mask);
        builder.Append(", ClientIp = ").Append(ClientIp);
        builder.Append(", Endpoint = ").Append(Endpoint);
        return true;
    }
}
