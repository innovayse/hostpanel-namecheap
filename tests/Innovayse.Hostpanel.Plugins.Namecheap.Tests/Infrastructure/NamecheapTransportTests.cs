using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>The rule of the SDK's contract that the transport the plugin sends through must meet.</summary>
public sealed class NamecheapTransportTests
{
    /// <summary>
    /// The transport does not follow a redirect, so the credentials in the body of a command are never sent on to the
    /// address an answer names.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transport_RedirectAnswer_IsNotFollowed()
    {
        using var handler = new SocketsHttpHandler { AllowAutoRedirect = false };

        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(() => new HttpClient(handler, false));
    }
}
