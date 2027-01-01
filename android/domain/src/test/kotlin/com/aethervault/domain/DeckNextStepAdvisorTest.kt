package com.aethervault.domain

import com.aethervault.catalog.core.DeckFormat
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

class DeckNextStepAdvisorTest {
    @Test
    fun commanderWithoutCommanderAsksToChoose() {
        val steps = DeckNextStepAdvisor.getNextSteps(DeckFormat.Commander, DeckStats(), 0, 0, 0)
        assertEquals(DeckNextStepKind.ChooseCommander, steps.first().kind)
    }

    @Test
    fun emptyConstructedAsksToAddCards() {
        val steps = DeckNextStepAdvisor.getNextSteps(DeckFormat.Modern, DeckStats(), 0, 0, 0)
        assertTrue(steps.any { it.kind == DeckNextStepKind.AddCards })
    }

    @Test
    fun txtParserReadsQuantityAndName() {
        val lines = DeckTxtFormat.parse("4 Lightning Bolt\n2 Counterspell")
        assertEquals(2, lines.size)
        assertEquals(4, lines[0].quantity)
        assertEquals("Lightning Bolt", lines[0].name)
    }
}
