package com.aethervault.domain

import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.MtgSearchPage
import com.aethervault.catalog.core.SearchOptions
import com.aethervault.catalog.data.CardRepository
import com.aethervault.catalog.data.DatabaseManager
import com.aethervault.catalog.data.ICardRepository
import com.aethervault.catalog.data.SearchOptionsApplier
import com.aethervault.catalog.data.SqliteOpener
import com.aethervault.catalog.data.TokenRepository
import com.aethervault.catalog.services.AppDataManager
import com.aethervault.catalog.services.CardPriceData
import com.aethervault.catalog.services.CardPriceDatabase
import com.aethervault.catalog.services.PriceDisplay
import java.io.File

interface ICatalogLifecycleService {
    val databaseManager: DatabaseManager
    val isReady: Boolean
    suspend fun initialize(onProgress: (String, Int) -> Unit = { _, _ -> }): Boolean
    suspend fun downloadDatabase(force: Boolean, onProgress: (String, Int) -> Unit = { _, _ -> }): Boolean
    fun disconnect()
}

interface ICardSearchService {
    suspend fun search(options: SearchOptions, limit: Int = 50, offset: Int = 0): MtgSearchPage
    suspend fun getCard(uuid: String): Card
}

interface ICollectionService {
    var collectionVersion: Int
    suspend fun addCard(uuid: String, quantity: Int = 1)
    suspend fun removeCard(uuid: String)
    suspend fun updateQuantity(uuid: String, quantity: Int)
    suspend fun getCollection(): List<CollectionItem>
    suspend fun getStats(): CollectionStats
}

interface IPriceService {
    suspend fun ensurePrices(onProgress: (String, Int) -> Unit = { _, _ -> })
    suspend fun getPrices(uuid: String): CardPriceData
    suspend fun getPricesBulk(uuids: List<String>): Map<String, CardPriceData>
    fun displayPrice(data: CardPriceData?): String
}

class CatalogLifecycleService(
    override val databaseManager: DatabaseManager,
    private val appData: AppDataManager,
    private val opener: SqliteOpener
) : ICatalogLifecycleService {
    override var isReady: Boolean = false
        private set

    override suspend fun initialize(onProgress: (String, Int) -> Unit): Boolean {
        return try {
            onProgress("Checking card database…", 5)
            if (!appData.hasValidMtgDatabase()) {
                onProgress("Downloading card database…", 10)
                appData.onProgress = onProgress
                appData.downloadDatabase()
            }
            onProgress("Opening databases…", 90)
            val ok = databaseManager.connect(
                appData.mtgDatabasePath().absolutePath,
                appData.collectionDatabasePath().absolutePath
            )
            isReady = ok
            if (ok) onProgress("Ready", 100)
            ok
        } catch (t: Throwable) {
            isReady = false
            onProgress(t.message ?: "Could not open the card database.", 0)
            false
        }
    }

    override suspend fun downloadDatabase(force: Boolean, onProgress: (String, Int) -> Unit): Boolean {
        databaseManager.disconnect()
        isReady = false
        appData.onProgress = onProgress
        appData.downloadDatabase(force)
        return initialize(onProgress)
    }

    override fun disconnect() {
        databaseManager.disconnect()
        isReady = false
    }
}

class CardSearchService(private val cards: ICardRepository) : ICardSearchService {
    override suspend fun search(options: SearchOptions, limit: Int, offset: Int): MtgSearchPage {
        val helper = cards.createSearchHelper()
        helper.searchCards(options.includeTokens)
        SearchOptionsApplier.apply(helper, options)
        helper.orderBy("c.name")
        if (limit > 0) helper.limit(limit)
        if (offset > 0) helper.offset(offset)
        val (page, total) = cards.searchAdvancedWithResultTotal(helper)
        return MtgSearchPage(page, total)
    }

    override suspend fun getCard(uuid: String) = cards.getCardDetails(uuid)
}

class CollectionService(private val repo: ICollectionRepository) : ICollectionService {
    override var collectionVersion: Int = 0
    override suspend fun addCard(uuid: String, quantity: Int) {
        repo.addCard(uuid, quantity)
        collectionVersion++
    }
    override suspend fun removeCard(uuid: String) {
        repo.removeCard(uuid)
        collectionVersion++
    }
    override suspend fun updateQuantity(uuid: String, quantity: Int) {
        repo.updateQuantity(uuid, quantity)
        collectionVersion++
    }
    override suspend fun getCollection() = repo.getCollection()
    override suspend fun getStats() = repo.getCollectionStats()
}

class PriceService(
    private val appData: AppDataManager,
    private val opener: SqliteOpener
) : IPriceService {
    private var db: CardPriceDatabase? = null

    override suspend fun ensurePrices(onProgress: (String, Int) -> Unit) {
        val path = appData.pricesDatabasePath()
        if (!path.exists() || path.length() < 1000) {
            appData.onProgress = onProgress
            runCatching { appData.downloadPrices() }
        }
        if (path.exists()) {
            db = CardPriceDatabase(path.absolutePath, opener).also { it.ensureDatabase() }
        }
    }

    override suspend fun getPrices(uuid: String) = db?.getPrices(uuid) ?: CardPriceData(uuid)
    override suspend fun getPricesBulk(uuids: List<String>) = db?.getPricesBulk(uuids) ?: uuids.associateWith { CardPriceData(it) }
    override fun displayPrice(data: CardPriceData?) = PriceDisplay.display(data)
}

fun createDomainGraph(appDataDir: File, opener: SqliteOpener): DomainGraph {
    val appData = AppDataManager(appDataDir)
    val database = DatabaseManager(opener)
    val cards = CardRepository(database)
    val tokens = TokenRepository(database)
    val collectionRepo = CollectionRepository(database)
    val deckRepo = DeckRepository(database)
    val validator = DeckValidator(cards)
    val builder = DeckBuilderService(deckRepo, cards, validator)
    val resolver = CardImportResolver(cards)
    return DomainGraph(
        appData = appData,
        database = database,
        cards = cards,
        tokens = tokens,
        collectionRepo = collectionRepo,
        deckRepo = deckRepo,
        catalog = CatalogLifecycleService(database, appData, opener),
        search = CardSearchService(cards),
        collection = CollectionService(collectionRepo),
        prices = PriceService(appData, opener),
        validator = validator,
        deckBuilder = builder,
        deckImporter = DeckImporter(deckRepo, resolver, builder),
        collectionImporter = CollectionImporter(collectionRepo, resolver),
        deckExporter = DeckExporter(deckRepo, cards)
    )
}

data class DomainGraph(
    val appData: AppDataManager,
    val database: DatabaseManager,
    val cards: ICardRepository,
    val tokens: TokenRepository,
    val collectionRepo: ICollectionRepository,
    val deckRepo: IDeckRepository,
    val catalog: ICatalogLifecycleService,
    val search: ICardSearchService,
    val collection: ICollectionService,
    val prices: IPriceService,
    val validator: DeckValidator,
    val deckBuilder: DeckBuilderService,
    val deckImporter: DeckImporter,
    val collectionImporter: CollectionImporter,
    val deckExporter: DeckExporter
)
