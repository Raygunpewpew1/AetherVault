package com.aethervault.coreui

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

class GridLayoutEngineTest {
    @Test
    fun emptyStateReturnsEmpty() {
        val result = GridLayoutEngine.calculate(GridState.Empty)
        assertTrue(result.commands.isEmpty())
    }

    @Test
    fun singleCardUsesThreeColumnsOnPhoneWidth() {
        val card = CardState(CardId("1"), "Test Card", "TST", "1", "scry1")
        val state = GridState(listOf(card), GridConfig(minCardWidth = 100f, cardSpacing = 8f, labelHeight = 42f), Viewport(360f, 800f, 0f))
        val result = GridLayoutEngine.calculate(state)
        assertEquals(1, result.commands.size)
        assertEquals(102.66f, result.cardWidth, 0.1f)
        val world = GridLayoutEngine.tryGetWorldRectForCardIndex(state, 0)!!
        assertEquals(result.commands[0].left, world.left, 0.05f)
    }
}
