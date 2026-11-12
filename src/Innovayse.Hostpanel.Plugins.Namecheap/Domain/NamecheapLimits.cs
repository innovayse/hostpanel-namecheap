namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain;

/// <summary>Limits of the Namecheap API that the plugin checks before it sends a command that costs money.</summary>
public static class NamecheapLimits
{
    /// <summary>The fewest years a registration or a renewal can cover.</summary>
    public const int MinYears = 1;

    /// <summary>The most years a registration or a renewal can cover.</summary>
    public const int MaxYears = 10;

    /// <summary>The only period Namecheap accepts for an incoming transfer.</summary>
    public const int TransferYears = 1;

    /// <summary>Tells whether a number of years can be bought.</summary>
    /// <param name="years">The number of years.</param>
    /// <returns><see langword="true"/> when Namecheap accepts the period.</returns>
    public static bool IsValidYears(int years)
    {
        return years is >= MinYears and <= MaxYears;
    }
}
