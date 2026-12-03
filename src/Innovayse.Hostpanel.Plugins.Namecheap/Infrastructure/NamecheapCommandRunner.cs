using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure;

/// <summary>
/// Runs the three shapes of command the clients share: one that answers a value, one that changes something and one
/// that buys something. A change or a purchase counts only when Namecheap confirms it in the answer.
/// </summary>
internal sealed class NamecheapCommandRunner
{
    /// <summary>Builds and sends the requests.</summary>
    private readonly NamecheapRequestSender _sender;

    /// <summary>Decides what a parsed answer means.</summary>
    private readonly NamecheapAnswers _answers;

    /// <summary>Initializes a new instance of the <see cref="NamecheapCommandRunner"/> class.</summary>
    /// <param name="sender">Sends the requests.</param>
    /// <param name="answers">Reads what an answer means.</param>
    public NamecheapCommandRunner(NamecheapRequestSender sender, NamecheapAnswers answers)
    {
        _sender = sender;
        _answers = answers;
    }

    /// <summary>Runs a command that answers a value.</summary>
    /// <typeparam name="T">The value.</typeparam>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="form">The parameters.</param>
    /// <param name="read">Reads the value out of the <c>CommandResponse</c> element.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="HttpRequestException">Namecheap answered an error status.</exception>
    /// <exception cref="PluginHttpException">The request did not complete or ran past its deadline.</exception>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer is not Namecheap's, or its error number is not a listed refusal.
    /// </exception>
    public async Task<NamecheapReply<T>> QueryAsync<T>(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> form,
        Func<XElement?, T?> read,
        CancellationToken ct)
        where T : class
    {
        var response = await _sender.SendAsync(connection, command, form, ct);
        return _answers.RefusalOf(response, command) is { } failure
            ? NamecheapReply<T>.Refused(failure)
            : NamecheapReply<T>.Answered(read(response.CommandResponse));
    }

    /// <summary>
    /// Runs a command that changes something and answers nothing else; the change counts only when Namecheap confirms
    /// it.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="form">The parameters.</param>
    /// <param name="resultName">The result element.</param>
    /// <param name="confirmAttribute">The attribute that says the change was made.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer says <c>OK</c> but does not confirm the change.
    /// </exception>
    public async Task<NamecheapReply> ChangeAsync(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> form,
        string resultName,
        string confirmAttribute,
        CancellationToken ct)
    {
        var response = await _sender.SendAsync(connection, command, form, ct);
        if (_answers.RefusalOf(response, command) is { } failure)
        {
            return NamecheapReply.Refused(failure);
        }

        NamecheapAnswers.Confirmed(response, resultName, confirmAttribute, command);
        return NamecheapReply.Accepted;
    }

    /// <summary>Runs a command that buys something; the purchase counts only when Namecheap confirms it.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="command">The command name.</param>
    /// <param name="form">The parameters.</param>
    /// <param name="resultName">The result element.</param>
    /// <param name="confirmAttribute">The attribute that says the purchase was made.</param>
    /// <param name="readExpiry">Reads the expiry out of the confirmed result element.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmed purchase, or the refusal. A refusal means nothing was bought.</returns>
    /// <exception cref="NamecheapUnexpectedReplyException">
    /// The answer says <c>OK</c> but does not confirm the purchase: whether money was spent is not known.
    /// </exception>
    public async Task<NamecheapReply<NamecheapPurchase>> PurchaseAsync(
        NamecheapConnection connection,
        string command,
        Dictionary<string, string> form,
        string resultName,
        string confirmAttribute,
        Func<XElement, DateTimeOffset?> readExpiry,
        CancellationToken ct)
    {
        var response = await _sender.SendAsync(connection, command, form, ct);
        if (_answers.RefusalOf(response, command) is { } failure)
        {
            return NamecheapReply<NamecheapPurchase>.Refused(failure);
        }

        var result = NamecheapAnswers.Confirmed(response, resultName, confirmAttribute, command);
        return NamecheapReply<NamecheapPurchase>.Answered(new NamecheapPurchase(readExpiry(result)));
    }
}
