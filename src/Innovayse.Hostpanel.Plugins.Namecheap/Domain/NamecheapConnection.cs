using System.Text;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>The Namecheap account a command runs against, checked and ready to use.</summary>
/// <param name="ApiUser">The API user name of the account. Printed masked, it can be an e-mail address.</param>
/// <param name="ApiKey">The API key. Secret.</param>
/// <param name="ClientIp">The address Namecheap has allow-listed for the account.</param>
/// <param name="Endpoint">The absolute https address of the API, without a query.</param>
public sealed record NamecheapConnection(string ApiUser, string ApiKey, string ClientIp, string Endpoint)
{
    /// <summary>The mask printed instead of a secret.</summary>
    private const string Mask = "***";

    /// <summary>
    /// Builds the connection from what the host saved. An account that cannot be used is refused here, so no command is
    /// sent with half an account. Namecheap asks for the calling address with every command, so it is required too.
    /// </summary>
    /// <param name="connection">The account as the host hands it over.</param>
    /// <param name="endpoint">The API address already chosen for the account.</param>
    /// <returns>
    /// The connection, or <see langword="null"/> when the user, the key or the calling address is missing.
    /// </returns>
    public static NamecheapConnection? TryCreate(RegistrarConnection connection, string endpoint)
    {
        if (string.IsNullOrWhiteSpace(connection.AccountName)
            || string.IsNullOrWhiteSpace(connection.ApiKey)
            || string.IsNullOrWhiteSpace(connection.ClientIp))
        {
            return null;
        }

        return new NamecheapConnection(
            connection.AccountName.Trim(),
            connection.ApiKey.Trim(),
            connection.ClientIp.Trim(),
            endpoint);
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
