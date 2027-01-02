namespace AetherVault.Core;

/// <summary>Default names for new decks, such as <c>Deck 3</c> from the current deck count.</summary>
public static class DeckDefaultName
{
    /// <summary>Next default name from how many decks already exist. Zero decks yields <c>Deck 1</c>.</summary>
    public static string FromDeckCount(int existingDeckCount)
    {
        int next = Math.Max(0, existingDeckCount) + 1;
        return $"Deck {next}";
    }

    /// <summary>
    /// Uses the typed name when the user entered one; otherwise the default from the current deck count.
    /// </summary>
    public static string Resolve(string? typedName, int existingDeckCount)
    {
        string trimmed = typedName?.Trim() ?? string.Empty;
        return trimmed.Length == 0 ? FromDeckCount(existingDeckCount) : trimmed;
    }
}
