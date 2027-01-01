package com.aethervault.catalog

import com.aethervault.catalog.core.MtgSearchPage
import com.aethervault.catalog.core.SearchOptions
import com.aethervault.catalog.data.CardRepository
import com.aethervault.catalog.data.DatabaseManager
import com.aethervault.catalog.data.ICardRepository
import com.aethervault.catalog.data.ITokenRepository
import com.aethervault.catalog.data.SearchOptionsApplier
import com.aethervault.catalog.data.SqliteOpener
import com.aethervault.catalog.data.TokenRepository
import com.aethervault.catalog.services.CardPriceDatabase
import java.io.File

data class MtgCatalogOptions(
    val mtgDatabasePath: String,
    val pricesDatabasePath: String? = null
)

class MtgCatalog private constructor(
    private val database: DatabaseManager,
    val cards: ICardRepository,
    val tokens: ITokenRepository,
    val prices: CardPriceDatabase?
) : AutoCloseable {
    suspend fun search(options: SearchOptions? = null, limit: Int = 50, offset: Int = 0): MtgSearchPage {
        val searchOptions = options ?: SearchOptions.default()
        val helper = cards.createSearchHelper()
        helper.searchCards(searchOptions.includeTokens)
        SearchOptionsApplier.apply(helper, searchOptions)
        helper.orderBy("c.name")
        if (limit > 0) helper.limit(limit)
        if (offset > 0) helper.offset(offset)
        val (cardsPage, total) = cards.searchAdvancedWithResultTotal(helper)
        return MtgSearchPage(cardsPage, total)
    }

    override fun close() {
        prices?.close()
        database.close()
    }

    companion object {
        fun open(options: MtgCatalogOptions, opener: SqliteOpener): MtgCatalog {
            require(options.mtgDatabasePath.isNotBlank())
            if (!File(options.mtgDatabasePath).exists()) {
                error("MTG database file was not found: ${options.mtgDatabasePath}")
            }
            val database = DatabaseManager(opener)
            check(database.connectMtg(options.mtgDatabasePath)) { "Could not open MTG database." }
            val prices = options.pricesDatabasePath?.takeIf { it.isNotBlank() }?.let {
                CardPriceDatabase(it, opener).also { db -> db.ensureDatabase() }
            }
            return MtgCatalog(database, CardRepository(database), TokenRepository(database), prices)
        }
    }
}
