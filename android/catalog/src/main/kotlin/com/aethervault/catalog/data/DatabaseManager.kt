package com.aethervault.catalog.data

import java.io.File

class DatabaseManager(
    private val opener: SqliteOpener
) : AutoCloseable {
    private var mtg: SqliteSession? = null
    private var collection: SqliteSession? = null
    var isMtgConnected = false
        private set
    var isConnected = false
        private set
    var hasCollectionAttached = false
        private set

    val mtgSession: SqliteSession
        get() = mtg ?: error("MTG database is not connected.")
    val collectionSession: SqliteSession
        get() = collection ?: error("Collection database is not connected.")

    @Synchronized
    fun connectMtg(mtgDbPath: String): Boolean {
        if (isMtgConnected && !hasCollectionAttached) return true
        if (isConnected) return true
        if (!File(mtgDbPath).exists()) return false
        disconnectInternal()
        mtg = opener.open(mtgDbPath, readOnly = true)
        isMtgConnected = true
        isConnected = false
        hasCollectionAttached = false
        return true
    }

    @Synchronized
    fun connect(mtgDbPath: String, collectionDbPath: String): Boolean {
        if (isConnected) return true
        if (!File(mtgDbPath).exists()) return false
        disconnectInternal()
        File(collectionDbPath).parentFile?.mkdirs()
        collection = opener.open(collectionDbPath, readOnly = false)
        ensureCollectionSchema(collection!!)
        mtg = opener.open(mtgDbPath, readOnly = false)
        val escaped = collectionDbPath.replace("'", "''")
        mtg!!.exec("ATTACH DATABASE '$escaped' AS col")
        isMtgConnected = true
        isConnected = true
        hasCollectionAttached = true
        return true
    }

    @Synchronized
    fun disconnect() = disconnectInternal()

    override fun close() = disconnect()

    private fun disconnectInternal() {
        try { mtg?.close() } catch (_: Exception) {}
        try { collection?.close() } catch (_: Exception) {}
        mtg = null
        collection = null
        isMtgConnected = false
        isConnected = false
        hasCollectionAttached = false
    }

    private fun ensureCollectionSchema(session: SqliteSession) {
        session.exec(SqlQueries.CreateCollectionTable)
        session.exec(SqlQueries.CreateDecksTable)
        session.exec(SqlQueries.CreateDeckCardsTable)
        val collectionCols = session.query(SqlQueries.CollectionTableInfo) { it.str("name").lowercase() }.toSet()
        if ("sort_order" !in collectionCols) {
            session.exec(SqlQueries.CollectionAddSortOrder)
            session.exec(SqlQueries.CollectionSeedSortOrder)
        }
        if ("is_foil" !in collectionCols) session.exec(SqlQueries.CollectionAddIsFoil)
        if ("is_etched" !in collectionCols) session.exec(SqlQueries.CollectionAddIsEtched)
        if ("reference_price_usd" !in collectionCols) session.exec(SqlQueries.CollectionAddReferencePriceUsd)
        if ("reference_captured_at" !in collectionCols) session.exec(SqlQueries.CollectionAddReferenceCapturedAt)
        val deckCols = session.query(SqlQueries.DecksTableInfo) { it.str("name") }.toSet()
        if ("CommanderName" !in deckCols) session.exec(SqlQueries.DecksAddCommanderName)
        if ("CommanderArchetype" !in deckCols) session.exec(SqlQueries.DecksAddCommanderArchetype)
    }
}
