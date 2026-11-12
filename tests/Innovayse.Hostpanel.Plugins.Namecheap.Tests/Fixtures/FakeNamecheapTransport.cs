using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>
/// The host's transport as the plugin sees it: a client with no base address, here backed by the fake Namecheap server.
/// </summary>
public sealed class FakeNamecheapTransport : IPanelTransport
{
    /// <summary>The fake Namecheap server every client sends to.</summary>
    private readonly FakeNamecheapServer _server;

    /// <summary>Initializes a new instance of the <see cref="FakeNamecheapTransport"/> class.</summary>
    /// <param name="server">The fake Namecheap server every client sends to.</param>
    public FakeNamecheapTransport(FakeNamecheapServer server)
    {
        _server = server;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        return new HttpClient(_server, disposeHandler: false);
    }
}
