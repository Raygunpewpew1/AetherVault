package com.aethervault.coreui

enum class ViewMode { Grid, List, TextOnly }

data class CardId(val value: String)

data class CardState(
    val id: CardId,
    val name: String,
    val setCode: String,
    val number: String,
    val scryfallId: String,
    val quantity: Int = 0,
    val isOnlineOnly: Boolean = false,
    val typeLine: String = "",
    val manaCost: String = "",
    val displayPrice: String = "",
    val imageId: String = scryfallId.ifEmpty { id.value }
)

data class GridConfig(
    val minCardWidth: Float = 100f,
    val cardSpacing: Float = 8f,
    val labelHeight: Float = 42f,
    val cardImageRatio: Float = 1.3968f,
    val viewMode: ViewMode = ViewMode.Grid
)

data class Viewport(val width: Float, val height: Float, val scrollY: Float)

data class GridState(val cards: List<CardState>, val config: GridConfig, val viewport: Viewport) {
    companion object {
        val Empty = GridState(emptyList(), GridConfig(), Viewport(0f, 0f, 0f))
    }
}

data class DrawCardCommand(val card: CardState, val left: Float, val top: Float, val right: Float, val bottom: Float, val index: Int)

data class RenderList(
    val commands: List<DrawCardCommand>,
    val totalHeight: Float,
    val visibleStart: Int,
    val visibleEnd: Int,
    val cardWidth: Float,
    val cardHeight: Float,
    val viewMode: ViewMode = ViewMode.Grid
) {
    companion object {
        val Empty = RenderList(emptyList(), 0f, 0, -1, 0f, 0f)
    }
}

object GridLayoutEngine {
    private const val ListRowHeight = 96f
    private const val TextRowHeight = 50f

    fun calculate(state: GridState): RenderList = when (state.config.viewMode) {
        ViewMode.List -> calculateList(state)
        ViewMode.TextOnly -> calculateTextOnly(state)
        ViewMode.Grid -> calculateGrid(state)
    }

    fun tryGetWorldRectForCardIndex(state: GridState, index: Int): DrawCardCommand? {
        val cards = state.cards
        if (index < 0 || index >= cards.size) return null
        val viewport = state.viewport
        val config = state.config
        val width = if (viewport.width > 0) viewport.width else 360f
        return when (config.viewMode) {
            ViewMode.List -> DrawCardCommand(cards[index], 0f, index * ListRowHeight, width, index * ListRowHeight + ListRowHeight, index)
            ViewMode.TextOnly -> DrawCardCommand(cards[index], 0f, index * TextRowHeight, width, index * TextRowHeight + TextRowHeight, index)
            ViewMode.Grid -> {
                val availWidth = width - 20f
                val columns = maxOf(1, ((availWidth - config.cardSpacing) / (config.minCardWidth + config.cardSpacing)).toInt())
                val cardWidth = (availWidth - config.cardSpacing * (columns + 1)) / columns
                val cardHeight = cardWidth * config.cardImageRatio + config.labelHeight
                val rowHeight = cardHeight + config.cardSpacing
                val row = index / columns
                val col = index % columns
                val x = 10f + config.cardSpacing + col * (cardWidth + config.cardSpacing)
                val y = config.cardSpacing + row * rowHeight
                DrawCardCommand(cards[index], x, y, x + cardWidth, y + cardHeight, index)
            }
        }
    }

    private fun calculateGrid(state: GridState): RenderList {
        val config = state.config
        val viewport = state.viewport
        val cards = state.cards
        var width = viewport.width
        if (width <= 0) width = 360f
        val availWidth = width - 20f
        val columns = maxOf(1, ((availWidth - config.cardSpacing) / (config.minCardWidth + config.cardSpacing)).toInt())
        val cardWidth = (availWidth - config.cardSpacing * (columns + 1)) / columns
        val cardHeight = cardWidth * config.cardImageRatio + config.labelHeight
        val rowHeight = cardHeight + config.cardSpacing
        val count = cards.size
        if (count == 0) return RenderList.Empty
        val rowCount = kotlin.math.ceil(count.toDouble() / columns).toInt()
        val totalHeight = rowCount * rowHeight + config.cardSpacing + 50f
        val effectiveOffset = maxOf(0f, viewport.scrollY)
        val viewportHeight = if (viewport.height > 0) viewport.height else 1000f
        val firstRow = maxOf(0, ((effectiveOffset - config.cardSpacing) / rowHeight).toInt())
        val lastRow = ((effectiveOffset + viewportHeight + config.cardSpacing) / rowHeight).toInt()
        val visibleStart = maxOf(0, minOf(count - 1, firstRow * columns))
        val visibleEnd = maxOf(0, minOf(count - 1, (lastRow + 1) * columns - 1))
        if (visibleStart >= count) return RenderList(emptyList(), totalHeight, 0, -1, cardWidth, cardHeight)
        val commands = (visibleStart..visibleEnd).map { i ->
            val row = i / columns
            val col = i % columns
            val x = 10f + config.cardSpacing + col * (cardWidth + config.cardSpacing)
            val y = config.cardSpacing + row * rowHeight
            DrawCardCommand(cards[i], x, y, x + cardWidth, y + cardHeight, i)
        }
        return RenderList(commands, totalHeight, visibleStart, visibleEnd, cardWidth, cardHeight)
    }

    private fun calculateList(state: GridState) = calculateRows(state, ListRowHeight, ViewMode.List)
    private fun calculateTextOnly(state: GridState) = calculateRows(state, TextRowHeight, ViewMode.TextOnly)

    private fun calculateRows(state: GridState, rowHeight: Float, mode: ViewMode): RenderList {
        val cards = state.cards
        val count = cards.size
        if (count == 0) return RenderList.Empty
        val width = if (state.viewport.width > 0) state.viewport.width else 360f
        val totalHeight = count * rowHeight + 50f
        val effectiveOffset = maxOf(0f, state.viewport.scrollY)
        val viewportHeight = if (state.viewport.height > 0) state.viewport.height else 1000f
        val visibleStart = maxOf(0, (effectiveOffset / rowHeight).toInt())
        val visibleEnd = minOf(count - 1, ((effectiveOffset + viewportHeight) / rowHeight).toInt() + 1)
        if (visibleStart >= count) return RenderList(emptyList(), totalHeight, 0, -1, width, rowHeight, mode)
        val commands = (visibleStart..visibleEnd).map { i ->
            DrawCardCommand(cards[i], 0f, i * rowHeight, width, i * rowHeight + rowHeight, i)
        }
        return RenderList(commands, totalHeight, visibleStart, visibleEnd, width, rowHeight, mode)
    }
}
