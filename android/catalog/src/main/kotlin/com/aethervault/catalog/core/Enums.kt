package com.aethervault.catalog.core

enum class LegalityStatus { Legal, Banned, Restricted, NotLegal }

enum class CardRarity { Common, Uncommon, Rare, Mythic, Special, Bonus }

enum class CardLayout {
    Normal, Split, Flip, Transform, ModalDfc, Meld, Leveler, Saga, Adventure,
    Planar, Scheme, Vanguard, Token, DoubleFacedToken, Emblem, Augment, Host,
    ArtSeries, ReversibleCard
}

enum class DeckFormat {
    Standard, Modern, Pioneer, Legacy, Vintage, Commander, Brawl, Pauper,
    PauperCommander, Oathbreaker, Historic, Alchemy, Timeless, Gladiator,
    Premodern, Oldschool, Duel, Future, Penny, Predh, StandardBrawl
}

enum class CommanderArchetype {
    Unknown, Aggro, Midrange, Control, Combo, Tribal, Voltron, Spellslinger,
    Tokens, Graveyard, Landfall, Aristocrats, Stax, GroupHug, SuperFriends
}

enum class MtgColor { White, Blue, Black, Red, Green }

enum class CollectionSortMode {
    Manual, Name, Cmc, Rarity, Color, Price, SetNumber, DateAdded, Quantity, Type, CmcHigh, PriceChangePercent
}

enum class DeckHubLayoutMode { List, Tiles }

enum class ScryfallSize { Small, Normal, Large, Png, ArtCrop, BorderCrop }

enum class ScryfallFace { Front, Back }

fun LegalityStatus.toDbString(): String = when (this) {
    LegalityStatus.Legal -> "legal"
    LegalityStatus.Banned -> "banned"
    LegalityStatus.Restricted -> "restricted"
    LegalityStatus.NotLegal -> "not_legal"
}

fun parseLegalityStatus(value: String?): LegalityStatus {
    if (value.isNullOrEmpty()) return LegalityStatus.NotLegal
    return when (value[0].lowercaseChar()) {
        'l' -> LegalityStatus.Legal
        'b' -> LegalityStatus.Banned
        'r' -> LegalityStatus.Restricted
        else -> LegalityStatus.NotLegal
    }
}

fun CardRarity.toDbString(): String = when (this) {
    CardRarity.Common -> "common"
    CardRarity.Uncommon -> "uncommon"
    CardRarity.Rare -> "rare"
    CardRarity.Mythic -> "mythic"
    CardRarity.Special -> "special"
    CardRarity.Bonus -> "bonus"
}

fun parseCardRarity(value: String?): CardRarity {
    if (value.isNullOrEmpty()) return CardRarity.Common
    if (value.equals("mythic rare", ignoreCase = true)) return CardRarity.Mythic
    return when (value[0].lowercaseChar()) {
        'c' -> CardRarity.Common
        'u' -> CardRarity.Uncommon
        'r' -> CardRarity.Rare
        'm' -> CardRarity.Mythic
        's' -> CardRarity.Special
        'b' -> CardRarity.Bonus
        else -> CardRarity.Common
    }
}

private val layoutDb = listOf(
    "normal", "split", "flip", "transform", "modal_dfc", "meld",
    "leveler", "saga", "adventure", "planar", "scheme", "vanguard",
    "token", "double_faced_token", "emblem", "augment", "host",
    "art_series", "reversible_card"
)

fun CardLayout.toDbString(): String = layoutDb[ordinal]

fun CardLayout.isDoubleFaced(): Boolean =
    this == CardLayout.Transform || this == CardLayout.ModalDfc ||
        this == CardLayout.Meld || this == CardLayout.DoubleFacedToken ||
        this == CardLayout.ReversibleCard

fun parseCardLayout(value: String?): CardLayout {
    if (value.isNullOrEmpty()) return CardLayout.Normal
    val idx = layoutDb.indexOfFirst { it.equals(value, ignoreCase = true) }
    return if (idx >= 0) CardLayout.entries[idx] else CardLayout.Normal
}

private val formatDb = listOf(
    "standard", "modern", "pioneer", "legacy", "vintage", "commander",
    "brawl", "pauper", "paupercommander", "oathbreaker", "historic",
    "alchemy", "timeless", "gladiator", "premodern", "oldschool",
    "duel", "future", "penny", "predh", "standardbrawl"
)

private val formatDisplay = listOf(
    "Standard", "Modern", "Pioneer", "Legacy", "Vintage", "Commander",
    "Brawl", "Pauper", "Pauper Commander", "Oathbreaker", "Historic",
    "Alchemy", "Timeless", "Gladiator", "Premodern", "Oldschool",
    "Duel Commander", "Future Standard", "Penny Dreadful", "Pre-DH",
    "Standard Brawl"
)

fun DeckFormat.toDbField(): String = formatDb[ordinal]
fun DeckFormat.toDisplayName(): String = formatDisplay[ordinal]

fun parseDeckFormat(value: String?): DeckFormat {
    if (value.isNullOrEmpty()) return DeckFormat.Standard
    val idx = formatDb.indexOfFirst { it.equals(value, ignoreCase = true) }
    return if (idx >= 0) DeckFormat.entries[idx] else DeckFormat.Standard
}

fun DeckFormat.usesCommanderZone(): Boolean =
    this == DeckFormat.Commander || this == DeckFormat.Brawl || this == DeckFormat.PauperCommander ||
        this == DeckFormat.Oathbreaker || this == DeckFormat.StandardBrawl

fun DeckFormat.isCommanderLikeRules(): Boolean =
    usesCommanderZone() || this == DeckFormat.Duel

fun MtgColor.toChar(): Char = charArrayOf('W', 'U', 'B', 'R', 'G')[ordinal]
fun MtgColor.toDisplayName(): String = listOf("White", "Blue", "Black", "Red", "Green")[ordinal]

fun CommanderArchetype.toDisplayName(): String = listOf(
    "Unknown", "Aggro", "Midrange", "Control", "Combo", "Tribal",
    "Voltron", "Spellslinger", "Tokens", "Graveyard", "Landfall",
    "Aristocrats", "Stax", "Group Hug", "Superfriends"
)[ordinal]
