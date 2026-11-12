namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>
/// The size beyond which an answer of Namecheap is not read, and the time a send or a read may take. The client refuses
/// an answer that announces more bytes before it reads any, and one that turns out larger while it is read. The reader
/// stops at the same number of characters, so one figure bounds all three and no answer can fill the memory.
/// </summary>
internal static class NamecheapResponseLimit
{
    /// <summary>The most bytes or characters of an answer that are read: far above the largest price list.</summary>
    public const int Max = 32 * 1024 * 1024;

    /// <summary>The longest the send, and then the read of the answer, may each take.</summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(60);
}
