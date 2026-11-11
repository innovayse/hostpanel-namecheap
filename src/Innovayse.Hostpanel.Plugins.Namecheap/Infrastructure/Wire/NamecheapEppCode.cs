using System.Text;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;

/// <summary>Spells an authorization code the way Namecheap wants it on the wire.</summary>
internal static class NamecheapEppCode
{
    /// <summary>
    /// Spells a code. Namecheap asks for a code with special characters to be sent base64 encoded behind a prefix, and
    /// takes
    /// a code of letters and digits as it is.
    /// </summary>
    /// <param name="code">The code. Secret.</param>
    /// <returns>The text to send.</returns>
    public static string ToWire(string code)
    {
        var plain = code.All(char.IsAsciiLetterOrDigit);
        return plain ? code : NamecheapFields.Base64Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(code));
    }
}
