namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;

/// <summary>One page of a list that Namecheap pages.</summary>
/// <typeparam name="T">The kind of entry.</typeparam>
/// <param name="Items">The entries of the page.</param>
/// <param name="TotalItems">
/// How many entries the whole list has, or <see langword="null"/> when the answer does not say.
/// </param>
internal sealed record NamecheapPage<T>(IReadOnlyList<T> Items, int? TotalItems);
