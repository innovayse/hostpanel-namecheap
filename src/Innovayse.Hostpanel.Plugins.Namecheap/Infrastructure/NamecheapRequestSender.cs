using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure;

/// <summary>
/// Builds and sends one request of the Namecheap XML API over the host's transport: a form encoded POST on a client
/// from <see cref="IPanelTransport"/>, so the host's address guard, timeouts and no retry rule apply. It adds the
/// credentials and reads the bounded answer; what the answer means is for the caller.
/// </summary>
/// <remarks>
/// Namecheap's examples put the API key in the query string. This sender puts the credentials and every parameter in
/// the body, so neither the key nor the account name can end up in an address, a proxy log or a client log; only the
/// command name is also put in the address, where it is no secret.
/// </remarks>
internal sealed class NamecheapRequestSender
{
    /// <summary>The host's transport; it hands out a fresh client for each call.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The bounded send and read of the SDK, on the system clock.</summary>
    private readonly PluginHttp _http = new(TimeProvider.System);

    /// <summary>Initializes a new instance of the <see cref="NamecheapRequestSender"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    public NamecheapRequestSender(IPanelTransport transport)
    {
        _transport = transport;
    }

    /// <summary>Sends a command and parses the envelope of the answer.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="parameters">The parameters of the command; not changed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed answer.</returns>
    /// <exception cref="HttpRequestException">Namecheap answered an error status.</exception>
    /// <exception cref="PluginHttpException">The request did not complete or ran past its deadline.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's envelope, or is larger than <see cref="NamecheapResponseLimit.Max"/>.
    /// </exception>
    public async Task<NamecheapResponse> SendAsync(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> parameters,
        CancellationToken ct)
    {
        // A copy, so the caller's parameters are never written to; the credentials are set last so a parameter of the
        // same name cannot replace them.
        var form = new Dictionary<string, string>(parameters, StringComparer.Ordinal)
        {
            [NamecheapFields.ApiUser] = connection.ApiUser,
            [NamecheapFields.ApiKey] = connection.ApiKey,
            [NamecheapFields.UserName] = connection.ApiUser,
            [NamecheapFields.ClientIp] = connection.ClientIp,
            [NamecheapFields.Command] = command,
        };

        var url = connection.Endpoint + "?" + NamecheapFields.Command + "=" + Uri.EscapeDataString(command);

        // The client is not disposed: the host owns the connection pool behind it.
        var client = _transport.CreateClient();
        var address = new Uri(url);
        using var request = new HttpRequestMessage(HttpMethod.Post, address)
        {
            Content = new FormUrlEncodedContent(form),
        };
        try
        {
            using var response = await _http.SendAsync(client, request, NamecheapResponseLimit.Deadline, ct);
            PluginHttp.EnsureFinalHost(response, address);
            response.EnsureSuccessStatusCode();

            var bytes = await _http.ReadBoundedAsync(
                response,
                NamecheapResponseLimit.Max,
                NamecheapResponseLimit.Deadline,
                ct);
            using var body = new StreamReader(new MemoryStream(bytes));
            return NamecheapResponseReader.Read(body, command);
        }
        catch (PluginHttpException exception) when (exception.Fault is PluginHttpFault.TooLarge
            or PluginHttpFault.UnexpectedHost)
        {
            // An answer that is too large or from another address is not Namecheap's: the outcome is not known.
            throw new NamecheapUnexpectedReplyException(command);
        }
    }
}
