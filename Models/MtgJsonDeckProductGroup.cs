namespace AetherVault.Models;

/// <summary>Sample decks that share a product (MTGJSON type + set code).</summary>
public sealed class MtgJsonDeckProductGroup : List<MtgJsonDeckListEntry>
{
    public MtgJsonDeckProductGroup(
        string productKey,
        string title,
        string subtitle,
        IEnumerable<MtgJsonDeckListEntry> decks)
        : base(decks)
    {
        ProductKey = productKey;
        Title = title;
        Subtitle = subtitle;
    }

    public string ProductKey { get; }

    public string Title { get; }

    public string Subtitle { get; }

    public int DeckCount => Count;

    public string HeaderText => $"{Title} ({DeckCount})";
}
