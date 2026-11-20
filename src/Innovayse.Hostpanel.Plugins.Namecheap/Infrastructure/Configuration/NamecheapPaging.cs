namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;

/// <summary>How the paged lists of Namecheap are read: where they start, how large a page is and where reading stops.</summary>
internal static class NamecheapPaging
{
    /// <summary>The first page of a paged list; Namecheap counts pages from one.</summary>
    public const int FirstPage = 1;

    /// <summary>The page size used to look a name up in a list; the most Namecheap allows.</summary>
    public const int ListPageSize = 100;

    /// <summary>The page size used to count the domains of the account; the least Namecheap allows.</summary>
    public const int CountPageSize = 10;

    /// <summary>The most pages read for one name before the answer is taken as not what Namecheap promises.</summary>
    public const int MaxListPages = 20;
}
