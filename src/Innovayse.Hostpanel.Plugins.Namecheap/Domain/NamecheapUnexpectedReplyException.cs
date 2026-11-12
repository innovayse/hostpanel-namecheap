namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// Namecheap answered something that is not the answer its API promises, an answer that does not confirm what was
/// asked, or an error number the plugin does not list as a refusal. The outcome of the command is not known, so a
/// caller treats it like a failed request and the host retries. The message names the command only, never the answer.
/// </summary>
public sealed class NamecheapUnexpectedReplyException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="NamecheapUnexpectedReplyException"/> class.</summary>
    /// <param name="command">The name of the command, which holds no secret.</param>
    public NamecheapUnexpectedReplyException(string command)
        : base($"The answer of Namecheap to '{command}' is not the answer its API promises.")
    {
    }
}
