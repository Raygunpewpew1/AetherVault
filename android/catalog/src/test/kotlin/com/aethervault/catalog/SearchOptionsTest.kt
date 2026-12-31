package com.aethervault.catalog

import com.aethervault.catalog.core.SearchOptions
import com.aethervault.catalog.data.MtgSearchHelper
import com.aethervault.catalog.data.SearchOptionsApplier
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue

class SearchOptionsTest {
    @Test
    fun activeFilterCountDefaultIsZero() {
        assertEquals(0, SearchOptions().activeFilterCount)
    }

    @Test
    fun activeFilterCountWithNameFilterIsOne() {
        assertEquals(1, SearchOptions(nameFilter = "Lotus").activeFilterCount)
    }

    @Test
    fun searchHelperNeverInterpolatesName() {
        val helper = MtgSearchHelper().searchCards().whereNameContains("Lotus'; DROP TABLE cards;--")
        val (sql, params) = helper.build()
        assertFalse(sql.contains("DROP TABLE"))
        assertTrue(params.values.any { it.toString().contains("Lotus") })
        assertTrue(sql.contains("LIKE @"))
    }

    @Test
    fun applierAppliesNameAndPrimarySide() {
        val helper = MtgSearchHelper().searchCards()
        SearchOptionsApplier.apply(helper, SearchOptions(nameFilter = "Bolt"))
        val (sql, params) = helper.build()
        assertTrue(sql.contains("c.name LIKE"))
        assertTrue(params.values.contains("%Bolt%"))
    }
}
