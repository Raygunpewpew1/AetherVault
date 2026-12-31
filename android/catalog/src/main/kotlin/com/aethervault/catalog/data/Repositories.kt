package com.aethervault.catalog.data

import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.CardLayout
import com.aethervault.catalog.core.CardRuling
import com.aethervault.catalog.core.ImportLookupRow
import com.aethervault.catalog.core.OtherPrintingSummary
import com.aethervault.catalog.core.SetBrowseRow
import com.aethervault.catalog.core.SetInfo
import com.aethervault.catalog.core.parseCardRarity

interface ICardRepository {
    suspend fun getCardByUuid(uuid: String): Card
    suspend fun getCardDetails(uuid: String): Card
    suspend fun getCardWithRulings(uuid: String): Card
    suspend fun getCardByNameAndSet(name: String, setCode: String): Card?
    suspend fun getCardByScryfallId(scryfallId: String): Card?
    suspend fun getCardRulings(uuid: String): List<CardRuling>
    suspend fun getOtherFaces(uuid: String): List<Card>
    suspend fun getFullCardPackage(uuid: String): List<Card>
    suspend fun getCards(uuids: List<String>): Map<String, Card>
    suspend fun getImportLookupRows(): List<ImportLookupRow>
    suspend fun searchCards(searchText: String, limit: Int = 100): List<Card>
    suspend fun searchAdvanced(helper: MtgSearchHelper): List<Card>
    suspend fun searchAdvancedWithResultTotal(helper: MtgSearchHelper): Pair<List<Card>, Int>
    suspend fun countAdvanced(helper: MtgSearchHelper): Int
    fun createSearchHelper(): MtgSearchHelper
    suspend fun getAllSets(): List<SetInfo>
    suspend fun getSetsBrowse(): List<SetBrowseRow>
    suspend fun hasFts(): Boolean
    suspend fun getOtherPrintingsByOracleId(oracleId: String, currentUuid: String): List<OtherPrintingSummary>
}

interface ITokenRepository {
    suspend fun getTokenByUuid(uuid: String): Card?
}

class CardRepository(private val db: DatabaseManager) : ICardRepository {
    override suspend fun getCardByUuid(uuid: String) = getCardWithLegalities(uuid)

    private fun getCardWithLegalities(uuid: String): Card {
        val rows = db.mtgSession.query(
            SqlQueries.BaseCardsAndTokens + SqlQueries.WhereUuidEquals,
            mapOf("uuid" to uuid),
            CardMapper::mapCard
        )
        return rows.firstOrNull() ?: Card()
    }

    override suspend fun getCardDetails(uuid: String): Card {
        val card = getCardWithLegalities(uuid)
        if (card.layout == CardLayout.Adventure || card.layout == CardLayout.Split) {
            val faces = getOtherFaces(uuid)
            if (faces.size > 1) card.text = faces[0].text + "\n---\n" + faces[1].text
        }
        return card
    }

    override suspend fun getCardWithRulings(uuid: String): Card {
        val card = getCardWithLegalities(uuid)
        if (card.uuid.isNotEmpty()) card.rulings = getCardRulings(uuid)
        return card
    }

    override suspend fun getCardByNameAndSet(name: String, setCode: String): Card? {
        if (name.isBlank() || setCode.isBlank()) return null
        return db.mtgSession.query(
            SqlQueries.BaseCardsAndTokens + SqlQueries.WhereNameAndSet,
            mapOf("name" to name.trim(), "set" to setCode.trim()),
            CardMapper::mapCard
        ).firstOrNull()?.takeIf { it.uuid.isNotEmpty() }
    }

    override suspend fun getCardByScryfallId(scryfallId: String): Card? {
        if (scryfallId.isBlank()) return null
        return db.mtgSession.query(
            SqlQueries.BaseCardsAndTokens + SqlQueries.WhereScryfallId,
            mapOf("sid" to scryfallId.trim()),
            CardMapper::mapCard
        ).firstOrNull()?.takeIf { it.uuid.isNotEmpty() }
    }

    override suspend fun getCardRulings(uuid: String): List<CardRuling> =
        db.mtgSession.query(SqlQueries.SelectRulings, mapOf("uuid" to uuid)) {
            CardRuling(it.str("date"), it.str("text"))
        }

    override suspend fun getOtherFaces(uuid: String): List<Card> {
        val raw = db.mtgSession.query(SqlQueries.SelectOtherFaces, mapOf("uuid" to uuid)) { it.str("otherFaceIds") }
            .firstOrNull().orEmpty()
        val ids = listOf(uuid) + CardMapper.parseOtherFaceIds(raw)
        return getCards(ids).values.sortedBy { it.side }
    }

    override suspend fun getFullCardPackage(uuid: String): List<Card> {
        val main = getCardWithRulings(uuid)
        if (main.uuid.isEmpty()) return emptyList()
        val cards = mutableListOf(main)
        val otherIds = CardMapper.parseOtherFaceIds(main.otherFaceIds)
        if (otherIds.isNotEmpty()) cards += getCards(otherIds).values
        if (main.relatedCards.isNotEmpty()) {
            getCards(main.relatedCards).forEach { (id, card) ->
                if (cards.none { it.uuid == id }) cards += card
            }
        }
        return cards.sortedBy { it.side }
    }

    override suspend fun getCards(uuids: List<String>): Map<String, Card> {
        val result = linkedMapOf<String, Card>()
        uuids.chunked(500).forEach { chunk ->
            if (chunk.isEmpty()) return@forEach
            val params = chunk.mapIndexed { i, id -> "u$i" to id }.toMap()
            val placeholders = params.keys.joinToString(",") { "@$it" }
            db.mtgSession.query(
                SqlQueries.BaseCardsAndTokens + " WHERE c.uuid IN ($placeholders)",
                params,
                CardMapper::mapCard
            ).forEach { result[it.uuid] = it }
        }
        return result
    }

    override suspend fun getImportLookupRows(): List<ImportLookupRow> =
        db.mtgSession.query(SqlQueries.SelectImportLookupRows) {
            ImportLookupRow(
                uuid = it.str("UUID"),
                name = it.str("Name"),
                faceName = it.str("FaceName").ifEmpty { null },
                setCode = it.str("SetCode"),
                setName = it.str("SetName").ifEmpty { null },
                number = it.str("Number").ifEmpty { null },
                scryfallId = it.str("ScryfallId").ifEmpty { null },
                asciiName = it.str("AsciiName").ifEmpty { null },
                printingRank = it.int("PrintingRank"),
                releaseDate = it.str("ReleaseDate").ifEmpty { null }
            )
        }

    override suspend fun searchCards(searchText: String, limit: Int): List<Card> {
        val helper = createSearchHelper().searchCards().whereNameContains(searchText).wherePrimarySideOnly().orderBy("c.name").limit(limit)
        return searchAdvanced(helper)
    }

    override suspend fun searchAdvanced(helper: MtgSearchHelper): List<Card> {
        val (sql, params) = helper.build()
        return db.mtgSession.query(sql, params, CardMapper::mapCard)
    }

    override suspend fun searchAdvancedWithResultTotal(helper: MtgSearchHelper): Pair<List<Card>, Int> {
        val (sql, params) = helper.buildWithResultTotal()
        var total = 0
        val cards = db.mtgSession.query(sql, params) { row ->
            if (total == 0) total = row.int(SqlQueries.ResultTotalCountColumnName)
            CardMapper.mapCard(row)
        }
        return cards to total
    }

    override suspend fun countAdvanced(helper: MtgSearchHelper): Int {
        val (sql, params) = helper.buildCount()
        return db.mtgSession.query(sql, params) { it.int("cnt") }.firstOrNull() ?: 0
    }

    override fun createSearchHelper() = MtgSearchHelper()

    override suspend fun getAllSets(): List<SetInfo> =
        db.mtgSession.query(SqlQueries.SelectSetsForFilter) { SetInfo(it.str("Code"), it.str("Name")) }

    override suspend fun getSetsBrowse(): List<SetBrowseRow> =
        db.mtgSession.query(SqlQueries.SelectSetsBrowse) {
            SetBrowseRow(
                it.str("Code"), it.str("Name"), it.str("ReleaseDate"), it.str("ParentCode"),
                it.str("ParentSetName"), it.int("IsPartialPreview") == 1, it.int("CardCount")
            )
        }

    override suspend fun hasFts(): Boolean =
        db.mtgSession.query(SqlQueries.FtsExistsCheck) { 1 }.isNotEmpty()

    override suspend fun getOtherPrintingsByOracleId(oracleId: String, currentUuid: String): List<OtherPrintingSummary> {
        val sql = if (db.hasCollectionAttached) SqlQueries.SelectOtherPrintingsByOracleId else SqlQueries.SelectOtherPrintingsByOracleIdCatalog
        return db.mtgSession.query(sql, mapOf("OracleId" to oracleId)) {
            OtherPrintingSummary(
                uuid = it.str("Uuid"),
                scryfallId = it.str("ScryfallId"),
                setCode = it.str("SetCode"),
                setName = it.str("SetName"),
                number = it.str("Number"),
                rarity = parseCardRarity(it.str("Rarity")),
                setReleaseDate = it.str("SetReleaseDate"),
                isCurrent = it.str("Uuid") == currentUuid,
                collectionQuantity = it.int("CollectionQuantity"),
                isFoilOwned = it.int("IsFoilOwned") != 0,
                isEtchedOwned = it.int("IsEtchedOwned") != 0
            )
        }
    }
}

class TokenRepository(private val db: DatabaseManager) : ITokenRepository {
    override suspend fun getTokenByUuid(uuid: String): Card? =
        db.mtgSession.query(SqlQueries.BaseCardsAndTokens + SqlQueries.WhereUuidEquals, mapOf("uuid" to uuid), CardMapper::mapCard)
            .firstOrNull()
}
