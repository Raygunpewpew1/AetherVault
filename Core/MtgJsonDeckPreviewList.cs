using AetherVault.Models;

namespace AetherVault.Core;

public sealed class MtgJsonDeckPreviewLine
{
    public int Quantity { get; init; }

    public string Name { get; init; } = "";

    public string DisplayText => $"{Quantity} {Name}";
}

/// <summary>Section of a sample-deck preview (Commander, Main, Sideboard).</summary>
public sealed class MtgJsonDeckPreviewGroup : List<MtgJsonDeckPreviewLine>
{
    public MtgJsonDeckPreviewGroup(string name, IEnumerable<MtgJsonDeckPreviewLine> lines)
        : base(lines)
    {
        Name = name;
        TotalQuantity = this.Sum(l => l.Quantity);
    }

    public string Name { get; }

    public int TotalQuantity { get; }

    public string HeaderText => $"{Name} ({TotalQuantity})";
}

/// <summary>Builds a readable preview of an MTGJSON sample deck before import.</summary>
public static class MtgJsonDeckPreviewList
{
    public static List<MtgJsonDeckPreviewGroup> Build(MtgJsonDeck deck)
    {
        var groups = new List<MtgJsonDeckPreviewGroup>();
        AddGroup(groups, "Commander", CombineCommanders(deck));
        AddGroup(groups, "Main", deck.MainBoard);
        AddGroup(groups, "Sideboard", deck.SideBoard);
        return groups;
    }

    public static int TotalCards(MtgJsonDeck deck) =>
        Build(deck).Sum(g => g.TotalQuantity);

    private static IEnumerable<MtgJsonDeckCard> CombineCommanders(MtgJsonDeck deck)
    {
        if (deck.Commander is { Count: > 0 })
            return deck.Commander;
        return deck.DisplayCommander ?? [];
    }

    private static void AddGroup(
        List<MtgJsonDeckPreviewGroup> groups,
        string name,
        IEnumerable<MtgJsonDeckCard>? cards)
    {
        if (cards == null)
            return;

        var lines = cards
            .Select(ToLine)
            .Where(l => l.Quantity > 0 && l.Name.Length > 0)
            .GroupBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new MtgJsonDeckPreviewLine
            {
                Name = g.First().Name,
                Quantity = g.Sum(x => x.Quantity)
            })
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (lines.Count > 0)
            groups.Add(new MtgJsonDeckPreviewGroup(name, lines));
    }

    private static MtgJsonDeckPreviewLine ToLine(MtgJsonDeckCard card)
    {
        string name = !string.IsNullOrWhiteSpace(card.Name)
            ? card.Name.Trim()
            : card.Uuid.Trim();
        return new MtgJsonDeckPreviewLine
        {
            Quantity = Math.Max(0, card.Count),
            Name = name
        };
    }
}
