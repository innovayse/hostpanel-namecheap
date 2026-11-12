namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>
/// The size beyond which an answer of Namecheap is not read. The client refuses an answer that announces more bytes
/// before it reads any, and one that turns out larger while it is read. The reader stops at the same number of
/// characters, so one figure bounds all three and no answer can fill the memory.
/// </summary>
internal static class NamecheapResponseLimit
{
    /// <summary>The most bytes or characters of an answer that are read: far above the largest price list.</summary>
    public const long Max = 32L * 1024 * 1024;
}
