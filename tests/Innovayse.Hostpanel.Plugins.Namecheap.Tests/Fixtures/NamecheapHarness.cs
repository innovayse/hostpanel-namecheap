using Innovayse.Hostpanel.Plugins.Namecheap.Application;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>
/// The real plugin wired to the real client, with the host's transport replaced by the fake Namecheap server: the only
/// thing faked is the HTTP boundary. It also holds the recorded log so a test can prove what never reaches it.
/// </summary>
public sealed class NamecheapHarness
{
    /// <summary>Initializes a new instance of the <see cref="NamecheapHarness"/> class.</summary>
    public NamecheapHarness()
    {
        Server.RequireKey(NamecheapSamples.ApiKey);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        Plugin = new NamecheapRegistrarPlugin(configuration, Log, new FakeNamecheapTransport(Server));
    }

    /// <summary>Gets the fake Namecheap server: arrange its account and read the requests it received.</summary>
    public FakeNamecheapServer Server { get; } = new();

    /// <summary>Gets the log the plugin wrote.</summary>
    public CapturingLogger<NamecheapRegistrarPlugin> Log { get; } = new();

    /// <summary>Gets the plugin under test.</summary>
    public NamecheapRegistrarPlugin Plugin { get; }

    /// <summary>Gets everything the plugin logged as one text.</summary>
    public string LoggedText => string.Join('\n', Log.Messages.Concat(Log.Scopes));
}
