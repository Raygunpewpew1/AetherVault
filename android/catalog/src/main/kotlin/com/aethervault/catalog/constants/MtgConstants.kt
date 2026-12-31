package com.aethervault.catalog.constants

object MtgConstants {
    const val CardTypeArtifact = "Artifact"
    const val CardTypeBattle = "Battle"
    const val CardTypeCreature = "Creature"
    const val CardTypeEnchantment = "Enchantment"
    const val CardTypeInstant = "Instant"
    const val CardTypeLand = "Land"
    const val CardTypePlaneswalker = "Planeswalker"
    const val CardTypeSorcery = "Sorcery"
    const val CardTypeLegendary = "Legendary"
    const val CardTypeBasicLand = "Basic Land"
    const val CardTypeOther = "Other"

    const val FileAllPrintings = "AllPrintings.sqlite"
    const val FileAllPrintingsZip = "MTG_App_DB.zip"
    const val FileCollectionDb = "MyCollection.sqlite"
    const val FilePricesDb = "prices.sqlite"
    const val AppRootFolder = "MTGApp"

    const val DatabaseDownloadUrl =
        "https://github.com/Raygunpewpew1/AetherVault/releases/latest/download/MTG_App_DB.zip"
    const val PricesBundleDownloadUrl =
        "https://github.com/Raygunpewpew1/AetherVault/releases/download/aethervault-prices-rolling/AetherVault_Prices.sqlite.zip"
    const val PricesBundleMetaUrl =
        "https://github.com/Raygunpewpew1/AetherVault/releases/download/aethervault-prices-rolling/prices_bundle_meta.txt"

    const val ScryfallUserAgent = "AetherVault/2.0 (https://github.com/Raygunpewpew1/AetherVault)"
    const val MtgJsonDeckListUrl = "https://mtgjson.com/api/v5/DeckList.json.zip"
    const val MtgJsonDeckListJsonUrl = "https://mtgjson.com/api/v5/DeckList.json"
    const val MtgJsonDeckBaseUrl = "https://mtgjson.com/api/v5/decks/"
}
