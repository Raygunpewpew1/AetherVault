package com.aethervault.catalog.services

import com.aethervault.catalog.data.SqliteOpener
import com.aethervault.catalog.data.SqliteSession
import com.aethervault.catalog.data.SqlQueries
import java.io.File

data class PriceEntry(
    val provider: String,
    val priceType: String,
    val finish: String,
    val currency: String,
    val price: Double
)

data class CardPriceData(
    val uuid: String,
    val entries: List<PriceEntry> = emptyList()
) {
    fun retail(provider: String, finish: String): Double? =
        entries.firstOrNull {
            it.provider.equals(provider, true) && it.priceType.equals("retail", true) && it.finish.equals(finish, true)
        }?.price
}

class CardPriceDatabase(
    private val path: String,
    private val opener: SqliteOpener
) : AutoCloseable {
    private var session: SqliteSession? = null

    fun ensureDatabase() {
        File(path).parentFile?.mkdirs()
        session = opener.open(path, readOnly = false)
        session!!.exec(SqlQueries.CreatePricesTable)
        session!!.exec(SqlQueries.CreatePricesIndex)
        session!!.exec(SqlQueries.CreatePricesUuidSourceIndex)
    }

    fun getPrices(uuid: String): CardPriceData {
        val s = session ?: return CardPriceData(uuid)
        val entries = s.query(SqlQueries.PricesGetByUuid, mapOf("uuid" to uuid)) {
            PriceEntry(it.str("provider"), it.str("PriceType"), it.str("finish"), it.str("currency"), it.dbl("price"))
        }
        return CardPriceData(uuid, entries)
    }

    fun getPricesBulk(uuids: List<String>): Map<String, CardPriceData> {
        if (uuids.isEmpty()) return emptyMap()
        val s = session ?: return uuids.associateWith { CardPriceData(it) }
        val result = uuids.associateWith { CardPriceData(it) }.toMutableMap()
        uuids.chunked(400).forEach { chunk ->
            val params = chunk.mapIndexed { i, id -> "u$i" to id }.toMap()
            val placeholders = params.keys.joinToString(",") { "@$it" }
            val sql = "SELECT uuid, provider, price_type AS PriceType, finish, currency, price FROM card_prices WHERE uuid IN ($placeholders) AND source = 'paper'"
            val grouped = mutableMapOf<String, MutableList<PriceEntry>>()
            s.query(sql, params) { row ->
                val uuid = row.str("uuid")
                grouped.getOrPut(uuid) { mutableListOf() } += PriceEntry(
                    row.str("provider"), row.str("PriceType"), row.str("finish"), row.str("currency"), row.dbl("price")
                )
            }
            grouped.forEach { (uuid, entries) -> result[uuid] = CardPriceData(uuid, entries) }
        }
        return result
    }

    fun count(): Long = session?.queryScalarLong(SqlQueries.PricesCount) ?: 0

    override fun close() {
        session?.close()
        session = null
    }
}

object PriceDisplay {
    private val vendors = listOf("tcgplayer", "cardmarket", "cardkingdom", "manapool")

    fun numeric(data: CardPriceData?, foil: Boolean = false, etched: Boolean = false): Double {
        if (data == null) return 0.0
        for (vendor in vendors) {
            val normal = data.retail(vendor, "normal") ?: 0.0
            val foilPrice = data.retail(vendor, "foil") ?: 0.0
            val etchedPrice = data.retail(vendor, "etched") ?: 0.0
            if (normal > 0 || foilPrice > 0 || etchedPrice > 0) {
                return when {
                    etched && etchedPrice > 0 -> etchedPrice
                    foil && foilPrice > 0 -> foilPrice
                    normal > 0 -> normal
                    foilPrice > 0 -> foilPrice
                    else -> etchedPrice
                }
            }
        }
        return 0.0
    }

    fun display(data: CardPriceData?): String {
        val value = numeric(data)
        return if (value > 0) "$" + String.format("%.2f", value) else ""
    }
}
