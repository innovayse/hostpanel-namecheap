namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>
/// The rule about the registry attributes (a nexus category, a company number) a host may send with an order. The
/// plugin has no table that maps a registry key to the parameter Namecheap expects for a top level domain, so it
/// cannot send any of them.
/// </summary>
public static class NamecheapExtendedAttributes
{
    /// <summary>
    /// Tells whether the attributes of an order can be sent. An order whose registry requires attributes the plugin
    /// cannot send is refused, never sent without them: dropping them silently would buy a domain the registry may
    /// later revoke.
    /// </summary>
    /// <param name="attributes">
    /// The attributes of the order, by the registry's own key; empty when there are none.
    /// </param>
    /// <returns><see langword="true"/> when there are no attributes to send.</returns>
    public static bool AreSendable(IReadOnlyDictionary<string, string> attributes)
    {
        return attributes.Count == 0;
    }
}
