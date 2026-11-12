using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>Splitting a domain name the way Namecheap addresses it.</summary>
public sealed class NamecheapDomainNameTests
{
    /// <summary>A name is split at its first dot, so a suffix with several labels stays whole.</summary>
    /// <param name="name">The name.</param>
    /// <param name="label">The expected first label.</param>
    /// <param name="tld">The expected rest.</param>
    [Theory]
    [InlineData("example.com", "example", "com")]
    [InlineData("example.co.uk", "example", "co.uk")]
    [InlineData(" example.com. ", "example", "com")]
    [InlineData("my-site.example.com", "my-site", "example.com")]
    [InlineData("xn--bcher-kva.example", "xn--bcher-kva", "example")]
    public void TrySplit_SplitsAtTheFirstDot(string name, string label, string tld)
    {
        var split = NamecheapDomainName.TrySplit(name);

        split.Should().Be(new NamecheapDomainName(label, tld));
        split!.Full.Should().Be($"{label}.{tld}");
    }

    /// <summary>
    /// Text that is not a name with two labels is not split, nor is a name with a character a label cannot hold, such
    /// as a comma that would make a list of several names.
    /// </summary>
    /// <param name="name">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("nodot")]
    [InlineData(".com")]
    [InlineData("a..com")]
    [InlineData("one.com,two.com")]
    [InlineData("exa mple.com")]
    [InlineData("example.com/path")]
    [InlineData("exam&ple.com")]
    [InlineData("example.co,m")]
    public void TrySplit_RefusesWhatIsNotAName(string? name)
    {
        NamecheapDomainName.TrySplit(name).Should().BeNull();
    }
}
