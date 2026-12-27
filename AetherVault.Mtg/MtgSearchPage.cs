using AetherVault.Models;

namespace AetherVault;

/// <summary>
/// One page of catalog search results plus the full match count.
/// </summary>
public sealed record MtgSearchPage(Card[] Cards, int TotalCount);
