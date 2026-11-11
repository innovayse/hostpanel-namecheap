namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>A request the fake Namecheap server received.</summary>
/// <param name="Url">The absolute address the request was sent to.</param>
/// <param name="Body">The form encoded body.</param>
public sealed record RecordedRequest(string Url, string Body)
{
    /// <summary>Gets the form fields of the body, decoded.</summary>
    public IReadOnlyDictionary<string, string> Form =>
        Body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(parts => Decode(parts[0]), parts => parts.Length > 1 ? Decode(parts[1]) : string.Empty);

    /// <summary>Gets the command the request carried.</summary>
    public string Command => Form.GetValueOrDefault("Command", string.Empty);

    /// <summary>Decodes one form encoded value.</summary>
    /// <param name="value">The encoded text.</param>
    /// <returns>The decoded text.</returns>
    private static string Decode(string value)
    {
        return Uri.UnescapeDataString(value.Replace('+', ' '));
    }
}
