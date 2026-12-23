namespace AetherVault.Core;

/// <summary>
/// Drops stale card-detail image callbacks after a fast swipe or face flip.
/// </summary>
public static class CardImageLoadGuard
{
    public static bool IsCurrent(
        int callbackGeneration,
        int currentGeneration,
        string? expectedScryfallId,
        string? expectedFace,
        string? currentScryfallId,
        string? currentFace)
    {
        return callbackGeneration == currentGeneration
            && string.Equals(expectedScryfallId, currentScryfallId, StringComparison.Ordinal)
            && string.Equals(expectedFace, currentFace, StringComparison.Ordinal);
    }
}
