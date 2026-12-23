namespace AetherVault.Tests.ImportExport;

public class DeckTxtFormatTests
{
    [Fact]
    public void Parse_ArenaStyle_SetsSetAndNumber()
    {
        var txt = "4 Opt (XLN) 65\n";
        var lines = DeckTxtFormat.Parse(txt, out var meta);
        Assert.Null(meta);
        Assert.Single(lines);
        Assert.Equal(4, lines[0].Quantity);
        Assert.Equal("Opt", lines[0].CardName);
        Assert.Equal("XLN", lines[0].SetCode);
        Assert.Equal("65", lines[0].CollectorNumber);
        Assert.Equal("Main", lines[0].Section);
    }

    [Fact]
    public void Parse_SideboardHeader_SwitchesSection()
    {
        var txt = "2 Shock\nSideboard\n1 Negate\n";
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Equal(2, lines.Count);
        Assert.Equal("Shock", lines[0].CardName);
        Assert.Equal("Main", lines[0].Section);
        Assert.Equal("Negate", lines[1].CardName);
        Assert.Equal("Sideboard", lines[1].Section);
    }

    [Fact]
    public void Parse_NameHeader_ReturnsDeckNameMetadata()
    {
        var txt = "Name: Azorius Control\n1 Plains\n";
        var lines = DeckTxtFormat.Parse(txt, out var meta);
        Assert.Equal("Azorius Control", meta);
        Assert.Single(lines);
    }

    [Fact]
    public void Parse_CmdrPrefix_UsesCommanderSection()
    {
        var txt = "CMDR: 1 Kenrith, the Returned King\n";
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Single(lines);
        Assert.Equal("Commander", lines[0].Section);
        Assert.Equal(1, lines[0].Quantity);
    }

    [Fact]
    public void Parse_SbPrefix_LineIsSideboard()
    {
        var txt = "SB: 2 Naturalize\n";
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Single(lines);
        Assert.Equal(2, lines[0].Quantity);
        Assert.Equal("Sideboard", lines[0].Section);
    }

    [Fact]
    public void Parse_TokensSection_SkipsTokenLines()
    {
        var txt = "1 Bird\nTokens\n1 Bird Token\nMain\n1 Bird\n";
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Equal("Bird", l.CardName));
    }

    [Fact]
    public void Parse_CommanderThenDeck_ManaBoxPlainSections()
    {
        var txt = "Commander\n1 The Ur-Dragon\nDeck\n1 Sol Ring\n";
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Equal(2, lines.Count);
        Assert.Equal("The Ur-Dragon", lines[0].CardName);
        Assert.Equal("Commander", lines[0].Section);
        Assert.Equal("Sol Ring", lines[1].CardName);
        Assert.Equal("Main", lines[1].Section);
    }

    [Fact]
    public void Parse_BracketSections_ManaBoxExportStyle()
    {
        var txt = """
            [COMMANDER]
            1 The Ur-Dragon

            [CREATURES]
            1 Sol Ring

            [LANDS]
            3 Forest
            """;
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Equal(3, lines.Count);
        Assert.Equal("The Ur-Dragon", lines[0].CardName);
        Assert.Equal("Commander", lines[0].Section);
        Assert.Equal("Sol Ring", lines[1].CardName);
        Assert.Equal("Main", lines[1].Section);
        Assert.Equal(3, lines[2].Quantity);
        Assert.Equal("Forest", lines[2].CardName);
        Assert.Equal("Main", lines[2].Section);
    }

    [Fact]
    public void Parse_ArenaSetTail_MultiQty_PlListCollector_SideboardHeader()
    {
        var txt = """
            1 Krenko, Mob Boss (CMM) 238
            33 Mountain (ECL) 282
            1 Rummaging Goblin (PLST) XLN-160
            1 Seize the Spotlight (SLD) 7044

            SIDEBOARD:
            1 Battle Squadron (EMA) 118
            1 Empty the Warrens (MMA) 112
            """;
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Equal(6, lines.Count);

        Assert.Equal("Krenko, Mob Boss", lines[0].CardName);
        Assert.Equal("CMM", lines[0].SetCode);
        Assert.Equal("238", lines[0].CollectorNumber);
        Assert.Equal("Main", lines[0].Section);

        Assert.Equal(33, lines[1].Quantity);
        Assert.Equal("Mountain", lines[1].CardName);
        Assert.Equal("ECL", lines[1].SetCode);
        Assert.Equal("282", lines[1].CollectorNumber);

        Assert.Equal("Rummaging Goblin", lines[2].CardName);
        Assert.Equal("PLST", lines[2].SetCode);
        Assert.Equal("XLN-160", lines[2].CollectorNumber);

        Assert.Equal("7044", lines[3].CollectorNumber);
        Assert.Equal("Main", lines[3].Section);

        Assert.Equal("Battle Squadron", lines[4].CardName);
        Assert.Equal("Sideboard", lines[4].Section);
        Assert.Equal("EMA", lines[4].SetCode);

        Assert.Equal("Empty the Warrens", lines[5].CardName);
        Assert.Equal("Sideboard", lines[5].Section);
        Assert.Equal("MMA", lines[5].SetCode);
    }

    [Fact]
    public void Parse_MoxfieldFoilMarker_StripsMarkerAndKeepsSetNumber()
    {
        var lines = DeckTxtFormat.Parse("1 Sol Ring (C21) 263 *F*\n1 Arcane Signet (CMM) 1 *E*\n", out _);
        Assert.Equal(2, lines.Count);
        Assert.Equal("Sol Ring", lines[0].CardName);
        Assert.Equal("C21", lines[0].SetCode);
        Assert.Equal("263", lines[0].CollectorNumber);
        Assert.Equal("Arcane Signet", lines[1].CardName);
    }

    [Fact]
    public void Parse_ArchidektCategoriesAndTags_MapSections()
    {
        var txt = """
            1x Atraxa, Praetors' Voice (cm2) 10 [Commander{top}] ^Have,#37d67a^
            1x Sol Ring (c21) 263 [Ramp]
            1x Swords to Plowshares (sta) 10 [Maybeboard{noDeck}{noPrice},Removal]
            1x Pyroblast (ice) 213 [Sideboard]
            """;
        var lines = DeckTxtFormat.Parse(txt, out _, out int skipped);

        Assert.Equal(1, skipped);
        Assert.Equal(3, lines.Count);
        Assert.Equal("Atraxa, Praetors' Voice", lines[0].CardName);
        Assert.Equal("Commander", lines[0].Section);
        Assert.Equal("cm2", lines[0].SetCode);
        Assert.Equal("Sol Ring", lines[1].CardName);
        Assert.Equal("Main", lines[1].Section);
        Assert.Equal("Pyroblast", lines[2].CardName);
        Assert.Equal("Sideboard", lines[2].Section);
    }

    [Fact]
    public void Parse_ArenaAboutBlock_ReadsNameAndSkipsHeader()
    {
        var txt = """
            About
            Name Mono Red Aggro

            Deck
            4 Monastery Swiftspear (KTK) 118

            Sideboard
            2 Abrade (DMU) 114
            """;
        var lines = DeckTxtFormat.Parse(txt, out var meta);
        Assert.Equal("Mono Red Aggro", meta);
        Assert.Equal(2, lines.Count);
        Assert.Equal("Main", lines[0].Section);
        Assert.Equal("Sideboard", lines[1].Section);
    }

    [Fact]
    public void Parse_MaybeboardHeader_SkipsCards()
    {
        var lines = DeckTxtFormat.Parse("4 Opt\nMaybeboard\n1 Negate\n", out _, out int skipped);
        Assert.Single(lines);
        Assert.Equal(1, skipped);
    }

    [Fact]
    public void Parse_HeaderlessBlankLineAfter60_IsSideboard()
    {
        var txt = "20 Mountain\n20 Lightning Bolt\n20 Goblin Guide\n\n3 Smash to Smithereens\n2 Abrade\n";
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Equal(5, lines.Count);
        Assert.All(lines.Take(3), l => Assert.Equal("Main", l.Section));
        Assert.All(lines.Skip(3), l => Assert.Equal("Sideboard", l.Section));
    }

    [Fact]
    public void Parse_HeaderlessCommanderBlock_IsCommander()
    {
        var txt = "1 Krenko, Mob Boss\n\n60 Mountain\n39 Goblin Guide\n";
        var lines = DeckTxtFormat.Parse(txt, out _);
        Assert.Equal("Commander", lines[0].Section);
        Assert.Equal("Main", lines[1].Section);
    }

    [Fact]
    public void Parse_HeaderlessSingleBlock_StaysMain()
    {
        var lines = DeckTxtFormat.Parse("1 Sol Ring\n1 Arcane Signet\n", out _);
        Assert.All(lines, l => Assert.Equal("Main", l.Section));
    }

    [Theory]
    [InlineData("Fire/Ice", "Fire // Ice")]
    [InlineData("Fire / Ice", "Fire // Ice")]
    [InlineData("Opt", null)]
    [InlineData("Who/What/When", null)]
    public void NormalizeSplitCardName_HandlesSingleSlash(string input, string? expected) =>
        Assert.Equal(expected, CardImportResolver.NormalizeSplitCardName(input));

    [Theory]
    [InlineData("Commander{top}", "Commander")]
    [InlineData("Ramp,Draw", "Main")]
    [InlineData("Sideboard", "Sideboard")]
    [InlineData("Maybeboard{noDeck}", null)]
    [InlineData("", "Main")]
    public void Sections_Classify_MapsThirdPartyBoards(string input, string? expected) =>
        Assert.Equal(expected, DeckCsvV1.Sections.Classify(input));

    [Theory]
    [InlineData("4", true, 4)]
    [InlineData("4x", true, 4)]
    [InlineData("", true, 1)]
    [InlineData("two", false, 0)]
    public void TryParseQuantity_HandlesCommonInputs(string input, bool ok, int expected)
    {
        Assert.Equal(ok, CsvImportHelpers.TryParseQuantity(input, out var qty));
        if (ok) Assert.Equal(expected, qty);
    }
}
