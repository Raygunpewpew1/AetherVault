using AetherVault.Core;
using AetherVault.Data;
using AetherVault.Models;
using AetherVault.Services.DeckBuilder;

namespace AetherVault.Tests.ImportExport;

public class DeckImportExportTests
{
    [Fact]
    public async Task ImportCsv_CreatesNewDeckWithSuffix_WhenNameCollides()
    {
        var deckRepo = new InMemoryDeckRepository();
        var cardRepo = new FakeCardRepository(new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase)
        {
            ["uuid1"] = new Card { Uuid = "uuid1", Name = "Opt", CardType = "Instant", Text = "", Legalities = LegalEverywhere() }
        });

        var validator = new DeckValidator(cardRepo);
        var deckService = new DeckBuilderService(deckRepo, validator, cardRepo);

        // Existing deck with same name
        await deckService.CreateDeckAsync("MyDeck", DeckFormat.Standard, "");

        var importer = new DeckImporter(deckService, cardRepo);

        var csv = string.Join("\n",
        [
            "Deck Name,Format,Section,Quantity,Card UUID",
            "MyDeck,standard,Main,1,uuid1",
        ]);

        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv));
        var result = await importer.ImportCsvAsync(stream);

        Assert.Equal(1, result.ImportedDecks);
        Assert.Single(result.ImportedDeckIds);

        var decks = await deckRepo.GetAllDecksAsync();
        Assert.Contains(decks, d => d.Name == "MyDeck");
        Assert.Contains(decks, d => d.Name == "MyDeck (import 2)");
        Assert.Equal(decks.Single(d => d.Name == "MyDeck (import 2)").Id, result.ImportedDeckIds[0]);
    }

    [Fact]
    public async Task ExportThenImport_RoundTrip_PreservesSectionsAndQuantities_WhenUuidPresent()
    {
        var deckRepo = new InMemoryDeckRepository();
        var cardRepo = new FakeCardRepository(new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase)
        {
            ["uuidA"] = new Card { Uuid = "uuidA", Name = "Shock", CardType = "Instant", Text = "", SetCode = "M21", Number = "159", ScryfallId = "s1", Legalities = LegalEverywhere() },
            ["uuidB"] = new Card { Uuid = "uuidB", Name = "Negate", CardType = "Instant", Text = "", SetCode = "M21", Number = "59", ScryfallId = "s2", Legalities = LegalEverywhere() },
        });

        var validator = new DeckValidator(cardRepo);
        var deckService = new DeckBuilderService(deckRepo, validator, cardRepo);

        int deckId = await deckService.CreateDeckAsync("RoundTrip", DeckFormat.Standard, "");
        var add1 = await deckService.AddCardAsync(deckId, "uuidA", 2, "Main");
        var add2 = await deckService.AddCardAsync(deckId, "uuidB", 1, "Sideboard");

        Assert.True(add1.IsSuccess);
        Assert.True(add2.IsSuccess);

        var exporter = new DeckExporter(deckRepo, cardRepo);
        var csvText = await exporter.ExportDeckToCsvAsync(deckId);
        Assert.Contains("Card UUID", csvText);

        var importer = new DeckImporter(deckService, cardRepo);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csvText));
        var importResult = await importer.ImportCsvAsync(stream);

        Assert.Equal(1, importResult.ImportedDecks);
        Assert.True(importResult.Errors.Count == 0);

        var allDecks = await deckRepo.GetAllDecksAsync();
        var imported = allDecks.Single(d => d.Name == "RoundTrip (import 2)");

        var cards = await deckRepo.GetDeckCardsAsync(imported.Id);
        Assert.Contains(cards, c => c.CardId == "uuidA" && c.Section == "Main" && c.Quantity == 2);
        Assert.Contains(cards, c => c.CardId == "uuidB" && c.Section == "Sideboard" && c.Quantity == 1);
    }

    [Fact]
    public async Task ImportCsv_ThirdPartyWithoutDeckNameColumn_ImportsSingleDeckWithBoards()
    {
        var (deckService, deckRepo, cardRepo) = CreateServices(
            new Card { Uuid = "u-opt", Name = "Opt", CardType = "Instant", Text = "", Legalities = LegalEverywhere() },
            new Card { Uuid = "u-shock", Name = "Shock", CardType = "Instant", Text = "", Legalities = LegalEverywhere() },
            new Card { Uuid = "u-negate", Name = "Negate", CardType = "Instant", Text = "", Legalities = LegalEverywhere() });

        var csv = string.Join("\n",
        [
            "Quantity,Name,Categories",
            "4,Opt,\"Draw,Cantrip\"",
            "2,Shock,Sideboard",
            "1,Negate,Maybeboard",
        ]);

        var importer = new DeckImporter(deckService, cardRepo);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv));
        var result = await importer.ImportFromFileStreamAsync(stream, "Izzet Tempo.csv");

        Assert.Equal(1, result.ImportedDecks);
        Assert.Equal(1, result.SkippedCards);
        Assert.Empty(result.UnresolvedCards);

        var deck = (await deckRepo.GetAllDecksAsync()).Single();
        Assert.Equal("Izzet Tempo", deck.Name);
        var cards = await deckRepo.GetDeckCardsAsync(deck.Id);
        Assert.Contains(cards, c => c.CardId == "u-opt" && c.Section == "Main" && c.Quantity == 4);
        Assert.Contains(cards, c => c.CardId == "u-shock" && c.Section == "Sideboard" && c.Quantity == 2);
        Assert.DoesNotContain(cards, c => c.CardId == "u-negate");
    }

    [Fact]
    public async Task ImportIntoDeck_AddsToExistingDeck_InsteadOfCreatingNewOne()
    {
        var (deckService, deckRepo, cardRepo) = CreateServices(
            new Card { Uuid = "u-opt", Name = "Opt", CardType = "Instant", Text = "", Legalities = LegalEverywhere() },
            new Card { Uuid = "u-shock", Name = "Shock", CardType = "Instant", Text = "", Legalities = LegalEverywhere() });

        int deckId = await deckService.CreateDeckAsync("Existing", DeckFormat.Standard, "");
        await deckService.AddCardAsync(deckId, "u-opt", 2, "Main");

        var importer = new DeckImporter(deckService, cardRepo);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("2 Opt\n3 Shock\n"));
        var result = await importer.ImportIntoDeckFromFileStreamAsync(deckId, stream, "more.txt");

        Assert.Equal(0, result.ImportedDecks);
        Assert.Equal(5, result.ImportedCards);
        Assert.Single(await deckRepo.GetAllDecksAsync());

        var cards = await deckRepo.GetDeckCardsAsync(deckId);
        Assert.Contains(cards, c => c.CardId == "u-opt" && c.Quantity == 4);
        Assert.Contains(cards, c => c.CardId == "u-shock" && c.Quantity == 3);
    }

    [Fact]
    public async Task ImportCsv_StaleUuid_FallsBackToNameLookup()
    {
        var (deckService, deckRepo, cardRepo) = CreateServices(
            new Card { Uuid = "u-opt", Name = "Opt", CardType = "Instant", Text = "", Legalities = LegalEverywhere() });

        var csv = "Deck Name,Section,Quantity,Card UUID,Card Name\nOld,Main,4,uuid-from-old-db,Opt\n";
        var importer = new DeckImporter(deckService, cardRepo);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv));
        var result = await importer.ImportCsvAsync(stream);

        Assert.Empty(result.UnresolvedCards);
        var deck = (await deckRepo.GetAllDecksAsync()).Single();
        var cards = await deckRepo.GetDeckCardsAsync(deck.Id);
        Assert.Contains(cards, c => c.CardId == "u-opt" && c.Quantity == 4);
    }

    private static (DeckBuilderService, InMemoryDeckRepository, FakeCardRepository) CreateServices(params Card[] cards)
    {
        var deckRepo = new InMemoryDeckRepository();
        var cardRepo = new FakeCardRepository(cards.ToDictionary(c => c.Uuid, StringComparer.OrdinalIgnoreCase));
        var deckService = new DeckBuilderService(deckRepo, new DeckValidator(cardRepo), cardRepo);
        return (deckService, deckRepo, cardRepo);
    }

    private sealed class InMemoryDeckRepository : IDeckRepository
    {
        private int _nextDeckId = 1;
        private readonly List<DeckEntity> _decks = [];
        private readonly List<DeckCardEntity> _cards = [];

        public Task<int> CreateDeckAsync(DeckEntity deck)
        {
            deck.Id = _nextDeckId++;
            deck.DateCreated = deck.DateCreated == default ? DateTime.Now : deck.DateCreated;
            deck.DateModified = deck.DateModified == default ? DateTime.Now : deck.DateModified;
            _decks.Add(Clone(deck));
            return Task.FromResult(deck.Id);
        }

        public Task UpdateDeckAsync(DeckEntity deck)
        {
            var idx = _decks.FindIndex(d => d.Id == deck.Id);
            if (idx >= 0)
            {
                _decks[idx] = Clone(deck);
            }
            return Task.CompletedTask;
        }

        public Task DeleteDeckAsync(int deckId)
        {
            _decks.RemoveAll(d => d.Id == deckId);
            _cards.RemoveAll(c => c.DeckId == deckId);
            return Task.CompletedTask;
        }

        public Task<DeckEntity?> GetDeckAsync(int deckId) =>
            Task.FromResult(_decks.FirstOrDefault(d => d.Id == deckId) is { } d ? Clone(d) : null);

        public Task<List<DeckEntity>> GetAllDecksAsync() =>
            Task.FromResult(_decks.Select(d =>
            {
                var c = Clone(d);
                c.CardCount = _cards.Where(x => x.DeckId == d.Id).Sum(x => x.Quantity);
                return c;
            }).ToList());

        public Task AddCardToDeckAsync(DeckCardEntity card)
        {
            var idx = _cards.FindIndex(c =>
                c.DeckId == card.DeckId &&
                string.Equals(c.CardId, card.CardId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(c.Section, card.Section, StringComparison.OrdinalIgnoreCase));

            if (idx >= 0)
            {
                _cards[idx] = Clone(card);
            }
            else
            {
                _cards.Add(Clone(card));
            }

            return Task.CompletedTask;
        }

        public Task RemoveCardFromDeckAsync(int deckId, string cardId, string section)
        {
            _cards.RemoveAll(c =>
                c.DeckId == deckId &&
                string.Equals(c.CardId, cardId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(c.Section, section, StringComparison.OrdinalIgnoreCase));
            return Task.CompletedTask;
        }

        public Task UpdateCardQuantityAsync(int deckId, string cardId, string section, int quantity)
        {
            var idx = _cards.FindIndex(c =>
                c.DeckId == deckId &&
                string.Equals(c.CardId, cardId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(c.Section, section, StringComparison.OrdinalIgnoreCase));

            if (idx >= 0)
            {
                var existing = _cards[idx];
                existing.Quantity = quantity;
                _cards[idx] = existing;
            }

            return Task.CompletedTask;
        }

        public Task<List<DeckCardEntity>> GetDeckCardsAsync(int deckId) =>
            Task.FromResult(_cards.Where(c => c.DeckId == deckId).Select(Clone).ToList());

        public Task<int> GetDeckCardCountAsync(int deckId) =>
            Task.FromResult(_cards.Where(c => c.DeckId == deckId).Sum(c => c.Quantity));

        public Task<List<DeckCardClaim>> GetDecksClaimingCardAsync(string cardId)
        {
            if (string.IsNullOrEmpty(cardId))
                return Task.FromResult(new List<DeckCardClaim>());

            return Task.FromResult(BuildClaims([cardId]).GetValueOrDefault(cardId) ?? []);
        }

        public Task<Dictionary<string, List<DeckCardClaim>>> GetCardAllocationsAsync(IEnumerable<string> cardIds) =>
            Task.FromResult(BuildClaims(cardIds));

        private Dictionary<string, List<DeckCardClaim>> BuildClaims(IEnumerable<string> cardIds)
        {
            var distinct = cardIds.Where(static u => !string.IsNullOrEmpty(u)).Distinct(StringComparer.Ordinal).ToArray();
            var map = new Dictionary<string, List<DeckCardClaim>>(StringComparer.Ordinal);
            foreach (var id in distinct)
                map[id] = [];

            foreach (var group in _cards
                .Where(c => map.ContainsKey(c.CardId))
                .GroupBy(c => (c.CardId, c.DeckId)))
            {
                var deck = _decks.FirstOrDefault(d => d.Id == group.Key.DeckId);
                map[group.Key.CardId].Add(new DeckCardClaim
                {
                    DeckId = group.Key.DeckId,
                    DeckName = deck?.Name ?? "",
                    CardId = group.Key.CardId,
                    Quantity = group.Sum(c => c.Quantity)
                });
            }

            return map;
        }

        public Task ApplyMutationsAsync(int deckId, IReadOnlyList<DeckCardPersistenceMutation> mutations)
        {
            foreach (var m in mutations)
            {
                switch (m.Kind)
                {
                    case DeckCardPersistenceKind.Remove:
                        _cards.RemoveAll(c =>
                            c.DeckId == deckId &&
                            string.Equals(c.CardId, m.CardId, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(c.Section, m.Section, StringComparison.OrdinalIgnoreCase));
                        break;
                    case DeckCardPersistenceKind.UpdateQuantity:
                        {
                            var idx = _cards.FindIndex(c =>
                                c.DeckId == deckId &&
                                string.Equals(c.CardId, m.CardId, StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(c.Section, m.Section, StringComparison.OrdinalIgnoreCase));
                            if (m.Quantity <= 0)
                            {
                                if (idx >= 0)
                                    _cards.RemoveAt(idx);
                            }
                            else if (idx >= 0)
                            {
                                var row = _cards[idx];
                                row.Quantity = m.Quantity;
                                _cards[idx] = row;
                            }
                            else
                            {
                                _cards.Add(new DeckCardEntity
                                {
                                    DeckId = deckId,
                                    CardId = m.CardId,
                                    Section = m.Section,
                                    Quantity = m.Quantity,
                                    DateAdded = m.DateAdded ?? DateTime.Now
                                });
                            }

                            break;
                        }
                    case DeckCardPersistenceKind.InsertOrReplace:
                        {
                            _cards.RemoveAll(c =>
                                c.DeckId == deckId &&
                                string.Equals(c.CardId, m.CardId, StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(c.Section, m.Section, StringComparison.OrdinalIgnoreCase));
                            _cards.Add(new DeckCardEntity
                            {
                                DeckId = deckId,
                                CardId = m.CardId,
                                Section = m.Section,
                                Quantity = m.Quantity,
                                DateAdded = m.DateAdded ?? DateTime.Now
                            });
                            break;
                        }
                }
            }

            return Task.CompletedTask;
        }

        private static DeckEntity Clone(DeckEntity d) => new()
        {
            Id = d.Id,
            Name = d.Name,
            Format = d.Format,
            Description = d.Description,
            CoverCardId = d.CoverCardId,
            DateCreated = d.DateCreated,
            DateModified = d.DateModified,
            CommanderId = d.CommanderId,
            CommanderName = d.CommanderName,
            PartnerId = d.PartnerId,
            ColorIdentity = d.ColorIdentity,
            CommanderArchetype = d.CommanderArchetype,
            CardCount = d.CardCount,
        };

        private static DeckCardEntity Clone(DeckCardEntity c) => new()
        {
            DeckId = c.DeckId,
            CardId = c.CardId,
            Quantity = c.Quantity,
            Section = c.Section,
            DateAdded = c.DateAdded,
        };
    }

    private static CardLegalities LegalEverywhere()
    {
        var legalities = new CardLegalities();
        foreach (var fmt in Enum.GetValues<DeckFormat>())
        {
            legalities[fmt] = LegalityStatus.Legal;
        }
        return legalities;
    }

    private sealed class FakeCardRepository : ICardRepository
    {
        private readonly Dictionary<string, Card> _cards;

        public FakeCardRepository(Dictionary<string, Card> cards)
        {
            _cards = cards;
        }

        public Task<Card> GetCardByUuidAsync(string uuid) => Task.FromResult(Get(uuid));
        public Task<Card> GetCardDetailsAsync(string uuid) => Task.FromResult(Get(uuid));
        public Task<Card> GetCardWithLegalitiesAsync(string uuid) => Task.FromResult(Get(uuid));
        public Task<Card> GetCardWithRulingsAsync(string uuid) => Task.FromResult(Get(uuid));
        public Task<Card> GetCardByFaceAndSetAsync(string faceName, string setCode) => throw new NotImplementedException();

        public Task<string> GetScryfallIdAsync(string cardUUID) => Task.FromResult(Get(cardUUID).ScryfallId);
        public Task<CardRuling[]> GetCardRulingsAsync(string uuid) => Task.FromResult(Array.Empty<CardRuling>());

        public Task<string[]> GetOtherFaceIdsAsync(string uuid) => Task.FromResult(Array.Empty<string>());
        public Task<Card[]> GetOtherFacesAsync(string uuid) => Task.FromResult(new[] { Get(uuid) });
        public Task<Card[]> GetFullCardPackageAsync(string uuid) => Task.FromResult(new[] { Get(uuid) });

        public Task<Dictionary<string, Card>> GetCardsAsync(string[] uuids)
        {
            var result = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in uuids)
            {
                if (_cards.TryGetValue(u, out var c))
                    result[u] = c;
            }
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<ImportLookupRow>> GetImportLookupRowsAsync() =>
            Task.FromResult<IReadOnlyList<ImportLookupRow>>(
            [
                .. _cards.Values.Select(c => new ImportLookupRow
                    {
                        Uuid = c.Uuid,
                        Name = c.Name,
                        SetCode = c.SetCode ?? "",
                        Number = c.Number,
                        ScryfallId = c.ScryfallId,
                    })
            ]);

        public Task<Card[]> SearchCardsAsync(string searchText, int limit = 100) => throw new NotImplementedException();
        public Task<Card[]> SearchAdvancedAsync(MtgSearchHelper searchHelper) => throw new NotImplementedException();
        public Task<(Card[] cards, int totalCount)> SearchAdvancedWithResultTotalAsync(MtgSearchHelper searchHelper) => throw new NotImplementedException();
        public Task<int> CountAdvancedAsync(MtgSearchHelper searchHelper) => throw new NotImplementedException();
        public MtgSearchHelper CreateSearchHelper() => throw new NotImplementedException();
        public Task<IReadOnlyList<SetInfo>> GetAllSetsAsync() => Task.FromResult<IReadOnlyList<SetInfo>>([]);

        public Task<IReadOnlyList<SetBrowseRow>> GetSetsBrowseAsync() => Task.FromResult<IReadOnlyList<SetBrowseRow>>([]);
        public Task<bool> HasFtsAsync() => Task.FromResult(false);

        public Task<IReadOnlyList<OtherPrintingSummary>> GetOtherPrintingsByOracleIdAsync(string oracleId, string currentUuid) =>
            Task.FromResult<IReadOnlyList<OtherPrintingSummary>>([]);

        public Task<Card?> GetCardByScryfallIdAsync(string scryfallId)
        {
            var card = _cards.Values.FirstOrDefault(c => string.Equals(c.ScryfallId, scryfallId, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(card);
        }
        public Task<Card?> GetCardByNameAndSetAsync(string name, string setCode)
        {
            var card = _cards.Values.FirstOrDefault(c =>
                string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(c.SetCode, setCode, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(card);
        }

        private Card Get(string uuid)
        {
            if (_cards.TryGetValue(uuid, out var card))
                return card;
            return new Card { Uuid = uuid, Name = uuid, CardType = "Instant", Text = "" };
        }
    }
}

