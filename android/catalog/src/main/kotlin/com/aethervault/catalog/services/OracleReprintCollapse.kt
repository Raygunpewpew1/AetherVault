package com.aethervault.catalog.services

import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.SearchOptions

object OracleReprintCollapse {
    fun getOracleGroupKey(card: Card): String =
        card.scryfallOracleId.trim().ifEmpty { card.uuid }

    fun shouldApply(options: SearchOptions, isCollectionQuery: Boolean = false): Boolean =
        !isCollectionQuery && !options.showAllPrintings && options.setFilter.isBlank()

    fun selectBestPrinting(sameOracle: List<Card>): Card {
        if (sameOracle.isEmpty()) return Card()
        if (sameOracle.size == 1) return sameOracle[0]
        return sameOracle.sortedWith(
            compareBy<Card> { if (isEnglish(it)) 0 else 1 }
                .thenBy { if (hasPaper(it)) 0 else 1 }
                .thenByDescending { it.setReleaseDate }
                .thenBy { if (it.edhRecRank > 0) it.edhRecRank else Int.MAX_VALUE }
                .thenByDescending { it.setCode }
                .thenBy { it.uuid }
        ).first()
    }

    private fun isEnglish(c: Card) = c.language.isBlank() || c.language.equals("English", true)
    private fun hasPaper(c: Card) = c.availability.contains("paper", true)
}
