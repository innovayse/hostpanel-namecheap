namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>The addresses of the Namecheap XML API.</summary>
public static class NamecheapEndpoints
{
    /// <summary>The live API address.</summary>
    public const string Live = "https://api.namecheap.com/xml.response";

    /// <summary>The sandbox API address: calls to it register no real domain and spend no money.</summary>
    public const string Sandbox = "https://api.sandbox.namecheap.com/xml.response";

    /// <summary>The host name of the live API, which a connection in test mode must never reach.</summary>
    public const string LiveHost = "api.namecheap.com";
}
