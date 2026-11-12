using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How an authorization code is spelled on the wire.</summary>
public sealed class NamecheapEppCodeTests
{
    /// <summary>
    /// A code of letters and digits is sent as it is; one with special characters is base64 encoded behind the prefix.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="expected">The text sent.</param>
    [Theory]
    [InlineData("abc123XYZ", "abc123XYZ")]
    [InlineData("r6790l&89k$68>", "base64:cjY3OTBsJjg5ayQ2OD4=")]
    [InlineData("with space", "base64:d2l0aCBzcGFjZQ==")]
    public void ToWire_SpellsTheCode(string code, string expected)
    {
        NamecheapEppCode.ToWire(code).Should().Be(expected);
    }
}
