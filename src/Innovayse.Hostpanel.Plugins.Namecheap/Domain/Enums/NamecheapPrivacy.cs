namespace Innovayse.Hostpanel.Plugins.Namecheap.Domain.Enums;

/// <summary>The state of the domain privacy subscription of one domain.</summary>
public enum NamecheapPrivacy
{
    /// <summary>The domain has no privacy subscription, so there is nothing to switch.</summary>
    NotPresent = 1,

    /// <summary>The domain has a privacy subscription and it is switched off.</summary>
    Disabled = 2,

    /// <summary>The domain has a privacy subscription and it is switched on.</summary>
    Enabled = 3,
}
