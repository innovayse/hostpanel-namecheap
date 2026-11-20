using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>
/// Decides what a parsed Namecheap answer means: a refusal, a confirmed change, or the last page of a list. Logs carry
/// command names and error numbers only, because Namecheap's own sentence can echo a domain or an account.
/// </summary>
internal sealed class NamecheapAnswers
{
    /// <summary>Structured logger for the refusals.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NamecheapAnswers"/> class.</summary>
    /// <param name="logger">Logger for the refusals.</param>
    public NamecheapAnswers(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Finds the result element of a command when it confirms the work. An <c>OK</c> envelope is not proof on its own:
    /// only the confirming attribute set to true says it was done.
    /// </summary>
    /// <param name="response">The parsed answer.</param>
    /// <param name="resultName">The result element.</param>
    /// <param name="confirmAttribute">The confirming attribute.</param>
    /// <param name="command">The command, for the exception.</param>
    /// <returns>The result element.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">The result is missing or does not confirm.</exception>
    public static XElement Confirmed(
        NamecheapResponse response,
        string resultName,
        string confirmAttribute,
        string command)
    {
        var result = response.CommandResponse.Child(resultName);
        if (result is null || !NamecheapXml.IsTrue(result.Attr(confirmAttribute)))
        {
            throw new NamecheapUnexpectedReplyException(command);
        }

        return result;
    }

    /// <summary>Tells whether a page is the last one of its list.</summary>
    /// <typeparam name="T">The kind of entry.</typeparam>
    /// <param name="listing">The page.</param>
    /// <param name="page">The page number, from one.</param>
    /// <param name="pageSize">The size of a page.</param>
    /// <returns>
    /// <see langword="true"/> when the page is empty, or the pages so far cover the size Namecheap reported, or
    /// Namecheap reported none and the page is not full.
    /// </returns>
    public static bool IsLastPage<T>(NamecheapPage<T> listing, int page, int pageSize)
    {
        if (listing.Items.Count == 0)
        {
            return true;
        }

        return listing.TotalItems is { } total ? page * pageSize >= total : listing.Items.Count < pageSize;
    }

    /// <summary>Reads the refusal out of an answer and logs its number.</summary>
    /// <param name="response">The parsed answer.</param>
    /// <param name="command">The command that was sent.</param>
    /// <returns>The failure, or <see langword="null"/> when Namecheap did not refuse.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The error number is not one of the listed refusals, so what became of the command is not known.
    /// </exception>
    public NamecheapFailure? RefusalOf(NamecheapResponse response, string command)
    {
        if (response.ErrorNumber is not { } number)
        {
            return null;
        }

        var failure = NamecheapFailures.Classify(number);
        if (failure is null)
        {
            _logger.LogWarning("Namecheap answered {Command} with the unlisted error {ErrorNumber}.", command, number);
            throw new NamecheapUnexpectedReplyException(command);
        }

        _logger.LogWarning("Namecheap refused {Command} with error {ErrorNumber}.", command, number);
        return failure;
    }
}
