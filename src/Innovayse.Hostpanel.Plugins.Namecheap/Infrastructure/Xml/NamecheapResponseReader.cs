using System.Xml;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>
/// The one place the body of a Namecheap answer is parsed. A DTD is prohibited and no resolver is set, so an answer
/// cannot pull in an entity or a file. A body that is not Namecheap's envelope says nothing about the command, so
/// reading it raises an exception instead of a verdict.
/// </summary>
internal static class NamecheapResponseReader
{
    /// <summary>The root element of every answer.</summary>
    private const string RootName = "ApiResponse";

    /// <summary>The attribute that holds the status of an answer.</summary>
    private const string StatusAttribute = "Status";

    /// <summary>The status of an answer to a command that was carried out.</summary>
    private const string OkStatus = "OK";

    /// <summary>The status of an answer to a command that was refused.</summary>
    private const string ErrorStatus = "ERROR";

    /// <summary>The element that holds the errors.</summary>
    private const string ErrorsName = "Errors";

    /// <summary>The element that holds one error.</summary>
    private const string ErrorName = "Error";

    /// <summary>The attribute that holds the number of an error.</summary>
    private const string ErrorNumberAttribute = "Number";

    /// <summary>The element that holds the result of a command.</summary>
    private const string CommandResponseName = "CommandResponse";

    /// <summary>The number reported for an error that came without a readable number.</summary>
    private const string UnknownErrorNumber = "0";

    /// <summary>The longest error number that is kept; a longer one is not a number of Namecheap's list.</summary>
    private const int MaxErrorNumberLength = 10;

    /// <summary>Reads the envelope of an answer.</summary>
    /// <param name="body">The response body, read as it is parsed.</param>
    /// <param name="command">The command that was sent, for the exception.</param>
    /// <returns>The error number or the result element.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The body is not XML, is larger than <see cref="NamecheapResponseLimit.Max"/> characters, is not Namecheap's
    /// envelope, or carries no known status.
    /// </exception>
    public static NamecheapResponse Read(TextReader body, string command)
    {
        XElement root;
        try
        {
            using var reader = XmlReader.Create(body, NewSettings());
            root = XDocument.Load(reader).Root ?? throw new NamecheapUnexpectedReplyException(command);
        }
        catch (XmlException)
        {
            // A gateway error page, say: what the command did is unknown, which is what a failed request means to a
            // caller.
            throw new NamecheapUnexpectedReplyException(command);
        }

        if (!string.Equals(root.Name.LocalName, RootName, StringComparison.OrdinalIgnoreCase))
        {
            throw new NamecheapUnexpectedReplyException(command);
        }

        var status = root.Attr(StatusAttribute);
        if (string.Equals(status, ErrorStatus, StringComparison.OrdinalIgnoreCase))
        {
            return new NamecheapResponse(ReadErrorNumber(root), null);
        }

        if (!string.Equals(status, OkStatus, StringComparison.OrdinalIgnoreCase))
        {
            throw new NamecheapUnexpectedReplyException(command);
        }

        return new NamecheapResponse(null, root.Child(CommandResponseName));
    }

    /// <summary>
    /// Builds how XML is read: no DTD, no resolver, a size limit. A new instance for each read, so no state is shared
    /// between calls.
    /// </summary>
    /// <returns>The settings.</returns>
    private static XmlReaderSettings NewSettings()
    {
        return new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = NamecheapResponseLimit.Max,
        };
    }

    /// <summary>Reads the number of the first error.</summary>
    /// <param name="root">The envelope.</param>
    /// <returns>
    /// The number when it is made of digits, otherwise a number no list knows. Namecheap's own sentence is not read.
    /// </returns>
    private static string ReadErrorNumber(XElement root)
    {
        var number = root.Child(ErrorsName).Child(ErrorName).Attr(ErrorNumberAttribute)?.Trim();
        return !string.IsNullOrEmpty(number) && number.Length <= MaxErrorNumberLength && number.All(char.IsAsciiDigit)
            ? number
            : UnknownErrorNumber;
    }
}
