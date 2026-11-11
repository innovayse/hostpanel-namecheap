using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>
/// The connection never prints its key or its account, so a log line or an exception that holds it cannot leak them.
/// Its credentials are checked and trimmed where it is built.
/// </summary>
public sealed class NamecheapConnectionPrintingTests
{
    /// <summary>The generated text of the connection masks the key and the user and keeps the address.</summary>
    [Fact]
    public void ToString_MasksTheKeyAndTheUser()
    {
        var connection = NamecheapConnection.TryCreate(NamecheapSamples.Connection(), NamecheapEndpoints.Live)!;

        var text = connection.ToString();

        text.Should().NotContain(NamecheapSamples.ApiKey).And.NotContain(NamecheapSamples.ApiUser);
        text.Should().Contain(NamecheapEndpoints.Live);
    }

    /// <summary>The user, the key and the calling address are trimmed.</summary>
    [Fact]
    public void TryCreate_TrimsTheCredentials()
    {
        var saved = new RegistrarConnection(" user ", " key ", null, " 203.0.113.10 ", false);

        var connection = NamecheapConnection.TryCreate(saved, NamecheapEndpoints.Sandbox)!;

        connection.ApiUser.Should().Be("user");
        connection.ApiKey.Should().Be("key");
        connection.ClientIp.Should().Be("203.0.113.10");
        connection.Endpoint.Should().Be(NamecheapEndpoints.Sandbox);
    }

    /// <summary>
    /// An account that lacks the user, the key or the calling address is no connection: Namecheap asks for all three
    /// with every command, and the manifest lists all three as required.
    /// </summary>
    /// <param name="user">The saved user name.</param>
    /// <param name="key">The saved key.</param>
    /// <param name="clientIp">The saved calling address.</param>
    [Theory]
    [InlineData(null, "key", "203.0.113.10")]
    [InlineData(" ", "key", "203.0.113.10")]
    [InlineData("user", null, "203.0.113.10")]
    [InlineData("user", " ", "203.0.113.10")]
    [InlineData("user", "key", null)]
    [InlineData("user", "key", " ")]
    public void TryCreate_RefusesAnAccountThatLacksACredential(string? user, string? key, string? clientIp)
    {
        var saved = new RegistrarConnection(user, key, null, clientIp, false);

        NamecheapConnection.TryCreate(saved, NamecheapEndpoints.Live).Should().BeNull();
    }
}
