package com.aethervault.domain

import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.ColorIdentity
import com.aethervault.catalog.core.parseDeckFormat
import com.aethervault.catalog.core.toDisplayName

data class CollectionItem(
    val cardUuid: String = "",
    val quantity: Int = 0,
    val isFoil: Boolean = false,
    val isEtched: Boolean = false,
    val referencePriceUsd: Double? = null,
    val referenceCapturedAt: String? = null,
    val dateAdded: String = "",
    val sortOrder: Int = 0,
    val card: Card = Card()
)

data class CollectionStats(
    val totalCards: Int = 0,
    val uniqueCards: Int = 0,
    val creatureCount: Int = 0,
    val spellCount: Int = 0,
    val landCount: Int = 0,
    val commonCount: Int = 0,
    val uncommonCount: Int = 0,
    val rareCount: Int = 0,
    val mythicCount: Int = 0,
    val foilCount: Int = 0,
    val totalValue: Double = 0.0,
    val avgCmc: Double = 0.0
)

data class DeckEntity(
    var id: Int = 0,
    var name: String = "",
    var format: String = "standard",
    var description: String = "",
    var coverCardId: String = "",
    var dateCreated: String = "",
    var dateModified: String = "",
    var commanderId: String = "",
    var commanderName: String = "",
    var partnerId: String = "",
    var colorIdentity: String = "",
    var commanderArchetype: String = "Unknown",
    var cardCount: Int = 0,
    var previewImageId: String = ""
) {
    val hasCommander get() = commanderName.isNotEmpty()
    val formatDisplay get() = parseDeckFormat(format).toDisplayName()
    val parsedColorIdentity get() = ColorIdentity.fromString(colorIdentity)
}

data class DeckCardEntity(
    val deckId: Int = 0,
    val cardId: String = "",
    val quantity: Int = 1,
    val section: String = "Main",
    val dateAdded: String = ""
)

data class DeckCardPersistenceMutation(
    val cardId: String,
    val section: String,
    val quantity: Int
)

object DeckCardSections {
    const val Main = "Main"
    const val Sideboard = "Sideboard"
    const val Commander = "Commander"
    const val Companion = "Companion"
}
