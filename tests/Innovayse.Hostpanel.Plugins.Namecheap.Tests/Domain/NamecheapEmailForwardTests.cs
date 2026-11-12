using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Domain;

/// <summary>How the source of a forwarding rule is read.</summary>
public sealed class NamecheapEmailForwardTests
{
    /// <summary>The mailbox is the part before the at sign, or the whole text when there is none.</summary>
    /// <param name="source">The source.</param>
    /// <param name="mailbox">The expected mailbox.</param>
    [Theory]
    [InlineData("info", "info")]
    [InlineData(" info ", "info")]
    [InlineData("info@example.com", "info")]
    public void MailboxOf_ReadsTheLocalPart(string source, string mailbox)
    {
        NamecheapEmailForward.MailboxOf(source).Should().Be(mailbox);
    }

    /// <summary>A rule belongs to a source and sends to a destination, ignoring case.</summary>
    [Fact]
    public void IsForAndSendsTo_IgnoreCase()
    {
        var rule = new NamecheapEmailForward("info", "Inbox@Destination.test");

        rule.IsFor("INFO@example.com").Should().BeTrue();
        rule.IsFor("sales").Should().BeFalse();
        rule.SendsTo(" inbox@destination.test ").Should().BeTrue();
        rule.SendsTo("other@destination.test").Should().BeFalse();
    }
}
