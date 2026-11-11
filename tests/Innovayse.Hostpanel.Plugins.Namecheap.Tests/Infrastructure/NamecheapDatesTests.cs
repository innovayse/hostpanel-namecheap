using System.Globalization;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How the dates of Namecheap are read.</summary>
public sealed class NamecheapDatesTests
{
    /// <summary>The dates of the published examples are read as UTC moments.</summary>
    /// <param name="text">The text Namecheap sends.</param>
    /// <param name="expected">The moment.</param>
    [Theory]
    [InlineData("04/30/2021", "2021-04-30T00:00:00Z")]
    [InlineData("4/30/2021 11:31:13 AM", "2021-04-30T11:31:13Z")]
    public void Parse_ReadsTheFormatsNamecheapUses(string text, string expected)
    {
        NamecheapDates.Parse(text).Should().Be(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture));
    }

    /// <summary>The culture of the request does not decide how a date is read.</summary>
    [Fact]
    public void Parse_IgnoresTheCurrentCulture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");

            NamecheapDates.Parse("04/30/2021").Should().Be(new DateTimeOffset(2021, 4, 30, 0, 0, 0, TimeSpan.Zero));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>Text that is not a date is not a date.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("soon")]
    public void Parse_AnswersNothingForWhatIsNotADate(string? text)
    {
        NamecheapDates.Parse(text).Should().BeNull();
    }
}
