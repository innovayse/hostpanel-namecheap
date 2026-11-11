namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

/// <summary>What a Namecheap command does, which decides how an error number of Namecheap is read.</summary>
public enum NamecheapCommandKind
{
    /// <summary>The command reads or changes a setting and spends no money.</summary>
    Query = 1,

    /// <summary>The command buys something: a registration, a transfer or a renewal.</summary>
    Purchase = 2,
}
