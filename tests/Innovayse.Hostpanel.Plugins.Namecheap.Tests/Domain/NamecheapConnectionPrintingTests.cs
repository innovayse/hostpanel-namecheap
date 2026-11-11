using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>
/// The connection never prints its key or its account, so a log line or an exception that holds it cannot leak them.
/// </summary>
public sealed class NamecheapConnectionPrintingTests
{
    /// <summary>The generated text of the connection masks the key and the user and keeps the address.</summary>
    [Fact]
    public void ToString_MasksTheKeyAndTheUser()
    {
        var connection = NamecheapConnection.TryCreate(NamecheapSamples.Connection())!;

        var text = connection.ToString();

        text.Should().NotContain(NamecheapSamples.ApiKey).And.NotContain(NamecheapSamples.ApiUser);
        text.Should().Contain(NamecheapEndpoints.Live);
    }

    /// <summary>The user and the key are trimmed; a missing client address becomes an empty text.</summary>
    [Fact]
    public void TryCreate_TrimsTheCredentials()
    {
        var saved = new RegistrarConnection(" user ", " key ", null, null, false);

        var connection = NamecheapConnection.TryCreate(saved)!;

        connection.ApiUser.Should().Be("user");
        connection.ApiKey.Should().Be("key");
        connection.ClientIp.Should().BeEmpty();
    }
}
