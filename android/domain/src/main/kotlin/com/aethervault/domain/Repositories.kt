package com.aethervault.domain

import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.parseCardRarity
import com.aethervault.catalog.data.DatabaseManager
import com.aethervault.catalog.data.SqlQueries

interface ICollectionRepository {
    suspend fun addCard(cardUuid: String, quantity: Int = 1, isFoil: Boolean = false, isEtched: Boolean = false)
    suspend fun removeCard(cardUuid: String)
    suspend fun clearCollection()
    suspend fun updateQuantity(cardUuid: String, quantity: Int, isFoil: Boolean = false, isEtched: Boolean = false)
    suspend fun getCollection(): List<CollectionItem>
    suspend fun getCollectionStats(): CollectionStats
    suspend fun isInCollection(cardUuid: String): Boolean
    suspend fun getQuantity(cardUuid: String): Int
    suspend fun getQuantities(cardUuids: Collection<String>): Map<String, Int>
    suspend fun reorder(orderedUuids: List<String>)
}

interface IDeckRepository {
    suspend fun createDeck(deck: DeckEntity): Int
    suspend fun updateDeck(deck: DeckEntity)
    suspend fun deleteDeck(deckId: Int)
    suspend fun getDeck(deckId: Int): DeckEntity?
    suspend fun getAllDecks(): List<DeckEntity>
    suspend fun addCardToDeck(card: DeckCardEntity)
    suspend fun removeCardFromDeck(deckId: Int, cardId: String, section: String)
    suspend fun updateCardQuantity(deckId: Int, cardId: String, section: String, quantity: Int)
    suspend fun getDeckCards(deckId: Int): List<DeckCardEntity>
    suspend fun getDeckCardCount(deckId: Int): Int
    suspend fun applyMutations(deckId: Int, mutations: List<DeckCardPersistenceMutation>)
}

class CollectionRepository(private val db: DatabaseManager) : ICollectionRepository {
    override suspend fun addCard(cardUuid: String, quantity: Int, isFoil: Boolean, isEtched: Boolean) {
        db.collectionSession.exec(
            SqlQueries.CollectionUpsertAddCard,
            mapOf("uuid" to cardUuid, "qty" to quantity, "isFoil" to isFoil, "isEtched" to isEtched)
        )
    }

    override suspend fun removeCard(cardUuid: String) {
        db.collectionSession.exec(SqlQueries.CollectionDeleteCard, mapOf("uuid" to cardUuid))
    }

    override suspend fun clearCollection() {
        db.collectionSession.exec(SqlQueries.CollectionDeleteAll)
    }

    override suspend fun updateQuantity(cardUuid: String, quantity: Int, isFoil: Boolean, isEtched: Boolean) {
        if (quantity <= 0) {
            removeCard(cardUuid)
            return
        }
        db.collectionSession.exec(
            SqlQueries.CollectionUpdateQuantity,
            mapOf("uuid" to cardUuid, "qty" to quantity, "isFoil" to isFoil, "isEtched" to isEtched)
        )
    }

    override suspend fun getCollection(): List<CollectionItem> {
        return db.mtgSession.query(SqlQueries.CollectionGridLoad) { row ->
            val card = Card(
                uuid = row.str("Uuid"),
                name = row.str("Name"),
                cardType = row.str("CardType"),
                manaCost = row.str("ManaCost"),
                cmc = row.dbl("ManaValue"),
                faceManaValue = row.dbl("FaceManaValue"),
                colorIdentity = row.str("ColorIdentity"),
                rarity = parseCardRarity(row.str("Rarity")),
                setCode = row.str("SetCode"),
                number = row.str("Number"),
                isOnlineOnly = row.int("IsOnlineOnly") == 1,
                scryfallId = row.str("ScryfallId")
            )
            CollectionItem(
                cardUuid = row.str("CardUuid"),
                quantity = row.int("Quantity"),
                isFoil = row.int("IsFoil") != 0,
                isEtched = row.int("IsEtched") != 0,
                referencePriceUsd = row.dbl("ReferencePriceUsd").takeIf { it > 0 },
                referenceCapturedAt = row.str("ReferenceCapturedAt").ifEmpty { null },
                dateAdded = row.str("DateAdded"),
                sortOrder = row.int("SortOrder"),
                card = card
            )
        }
    }

    override suspend fun getCollectionStats(): CollectionStats {
        return db.mtgSession.query(SqlQueries.CollectionStatsAggregates) { row ->
            val nonLand = row.int("NonLandCount")
            val totalCmc = row.dbl("TotalCMC")
            CollectionStats(
                totalCards = row.int("TotalCards"),
                uniqueCards = row.int("UniqueCards"),
                creatureCount = row.int("CreatureCount"),
                spellCount = row.int("SpellCount"),
                landCount = row.int("LandCount"),
                commonCount = row.int("CommonCount"),
                uncommonCount = row.int("UncommonCount"),
                rareCount = row.int("RareCount"),
                mythicCount = row.int("MythicCount"),
                foilCount = row.int("FoilCount"),
                avgCmc = if (nonLand > 0) totalCmc / nonLand else 0.0
            )
        }.firstOrNull() ?: CollectionStats()
    }

    override suspend fun isInCollection(cardUuid: String) =
        db.collectionSession.query(SqlQueries.CollectionCheckExists, mapOf("uuid" to cardUuid)) { 1 }.isNotEmpty()

    override suspend fun getQuantity(cardUuid: String) =
        db.collectionSession.query(SqlQueries.CollectionGetQuantity, mapOf("uuid" to cardUuid)) { it.int("quantity") }.firstOrNull() ?: 0

    override suspend fun getQuantities(cardUuids: Collection<String>): Map<String, Int> {
        if (cardUuids.isEmpty()) return emptyMap()
        val result = cardUuids.associateWith { 0 }.toMutableMap()
        cardUuids.chunked(400).forEach { chunk ->
            val params = chunk.mapIndexed { i, id -> "u$i" to id }.toMap()
            val sql = "SELECT card_uuid, quantity FROM my_collection WHERE card_uuid IN (${params.keys.joinToString(",") { "@$it" }})"
            db.collectionSession.query(sql, params) {
                result[it.str("card_uuid")] = it.int("quantity")
            }
        }
        return result
    }

    override suspend fun reorder(orderedUuids: List<String>) {
        db.collectionSession.transaction {
            orderedUuids.forEachIndexed { index, uuid ->
                db.collectionSession.exec(SqlQueries.CollectionReorderItem, mapOf("sortOrder" to index, "uuid" to uuid))
            }
        }
    }
}

class DeckRepository(private val db: DatabaseManager) : IDeckRepository {
    override suspend fun createDeck(deck: DeckEntity): Int {
        db.collectionSession.exec(
            SqlQueries.DeckInsert,
            mapOf(
                "Name" to deck.name,
                "Format" to deck.format,
                "Description" to deck.description,
                "CoverCardId" to deck.coverCardId,
                "CommanderId" to deck.commanderId,
                "CommanderName" to deck.commanderName,
                "PartnerId" to deck.partnerId,
                "ColorIdentity" to deck.colorIdentity,
                "CommanderArchetype" to deck.commanderArchetype.ifEmpty { "Unknown" }
            )
        )
        return db.collectionSession.query(SqlQueries.DeckGetLastId) { it.int("Id") }.first()
    }

    override suspend fun updateDeck(deck: DeckEntity) {
        db.collectionSession.exec(
            SqlQueries.DeckUpdate,
            mapOf(
                "Name" to deck.name,
                "Description" to deck.description,
                "CoverCardId" to deck.coverCardId,
                "CommanderId" to deck.commanderId,
                "CommanderName" to deck.commanderName,
                "PartnerId" to deck.partnerId,
                "ColorIdentity" to deck.colorIdentity,
                "CommanderArchetype" to deck.commanderArchetype.ifEmpty { "Unknown" },
                "Id" to deck.id
            )
        )
    }

    override suspend fun deleteDeck(deckId: Int) {
        db.collectionSession.transaction {
            db.collectionSession.exec(SqlQueries.DeckDeleteCards, mapOf("Id" to deckId))
            db.collectionSession.exec(SqlQueries.DeckDelete, mapOf("Id" to deckId))
        }
    }

    override suspend fun getDeck(deckId: Int): DeckEntity? =
        db.collectionSession.query(SqlQueries.DeckGet, mapOf("Id" to deckId), ::mapDeck).firstOrNull()

    override suspend fun getAllDecks(): List<DeckEntity> =
        db.collectionSession.query(SqlQueries.DeckGetAll, mapper = ::mapDeck)

    override suspend fun addCardToDeck(card: DeckCardEntity) {
        db.collectionSession.exec(
            SqlQueries.DeckAddCard,
            mapOf(
                "DeckId" to card.deckId,
                "CardId" to card.cardId,
                "Quantity" to card.quantity,
                "Section" to card.section,
                "DateAdded" to card.dateAdded.ifEmpty { java.time.Instant.now().toString() }
            )
        )
    }

    override suspend fun removeCardFromDeck(deckId: Int, cardId: String, section: String) {
        db.collectionSession.exec(
            SqlQueries.DeckRemoveCard,
            mapOf("DeckId" to deckId, "CardId" to cardId, "Section" to section)
        )
    }

    override suspend fun updateCardQuantity(deckId: Int, cardId: String, section: String, quantity: Int) {
        if (quantity <= 0) {
            removeCardFromDeck(deckId, cardId, section)
            return
        }
        db.collectionSession.exec(
            SqlQueries.DeckUpdateCardQuantity,
            mapOf("DeckId" to deckId, "CardId" to cardId, "Section" to section, "Quantity" to quantity)
        )
    }

    override suspend fun getDeckCards(deckId: Int): List<DeckCardEntity> =
        db.collectionSession.query(SqlQueries.DeckGetCards, mapOf("DeckId" to deckId)) {
            DeckCardEntity(it.int("DeckId"), it.str("CardId"), it.int("Quantity"), it.str("Section"), it.str("DateAdded"))
        }

    override suspend fun getDeckCardCount(deckId: Int): Int =
        db.collectionSession.queryScalarLong(SqlQueries.DeckGetCardCount, mapOf("DeckId" to deckId)).toInt()

    override suspend fun applyMutations(deckId: Int, mutations: List<DeckCardPersistenceMutation>) {
        db.collectionSession.transaction {
            mutations.forEach { m ->
                if (m.quantity <= 0) {
                    db.collectionSession.exec(SqlQueries.DeckRemoveCard, mapOf("DeckId" to deckId, "CardId" to m.cardId, "Section" to m.section))
                } else {
                    db.collectionSession.exec(
                        SqlQueries.DeckAddCard,
                        mapOf("DeckId" to deckId, "CardId" to m.cardId, "Quantity" to m.quantity, "Section" to m.section, "DateAdded" to java.time.Instant.now().toString())
                    )
                }
            }
        }
    }

    private fun mapDeck(row: com.aethervault.catalog.data.SqlRow) = DeckEntity(
        id = row.int("Id"),
        name = row.str("Name"),
        format = row.str("Format"),
        description = row.str("Description"),
        coverCardId = row.str("CoverCardId"),
        dateCreated = row.str("DateCreated"),
        dateModified = row.str("DateModified"),
        commanderId = row.str("CommanderId"),
        commanderName = row.str("CommanderName"),
        partnerId = row.str("PartnerId"),
        colorIdentity = row.str("ColorIdentity"),
        commanderArchetype = row.str("CommanderArchetype").ifEmpty { "Unknown" },
        cardCount = row.int("CardCount")
    )
}
