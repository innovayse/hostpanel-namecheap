using System.Globalization;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Infrastructure;

/// <summary>How the dates of Namecheap are read.</summary>
public sealed class NamecheapDatesTests
{
    /// <summary>
    /// The dates of the published examples are read as UTC moments, and so is the date of a renewal, whose time some
    /// servers write with a narrow no-break space (U+202F) or a no-break space (U+00A0) before the AM or PM.
    /// </summary>
    /// <param name="text">The text Namecheap sends.</param>
    /// <param name="expected">The moment.</param>
    [Theory]
    [InlineData("04/30/2021", "2021-04-30T00:00:00Z")]
    [InlineData("4/30/2021 11:31:13 AM", "2021-04-30T11:31:13Z")]
    [InlineData("12/14/2034 1:01:07\u202FPM", "2034-12-14T13:01:07Z")]
    [InlineData("12/14/2034 1:01:07\u00A0PM", "2034-12-14T13:01:07Z")]
    public void Parse_ReadsTheFormatsNamecheapUses(string text, string expected)
    {
        NamecheapDates.Parse(text).Should().Be(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The culture of the request does not decide how a date is read. The date is read on a thread of its own that
    /// carries the culture, so no state shared with another test is changed.
    /// </summary>
    /// <param name="culture">The name of the culture the request was made in.</param>
    [Theory]
    [InlineData("ru-RU")]
    [InlineData("hy-AM")]
    [InlineData("de-DE")]
    public void Parse_IgnoresTheCultureOfTheCaller(string culture)
    {
        DateTimeOffset? parsed = null;
        var reader = new Thread(() =>
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            parsed = NamecheapDates.Parse("04/30/2021");
        });

        reader.Start();
        reader.Join();

        parsed.Should().Be(new DateTimeOffset(2021, 4, 30, 0, 0, 0, TimeSpan.Zero));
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
