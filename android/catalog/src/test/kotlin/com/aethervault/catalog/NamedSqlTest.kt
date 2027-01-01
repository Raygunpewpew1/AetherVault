package com.aethervault.catalog

import com.aethervault.catalog.data.bindNamed
import kotlin.test.Test
import kotlin.test.assertEquals

class NamedSqlTest {
    @Test
    fun bindsNamedParametersInOrder() {
        val bound = bindNamed("SELECT * FROM cards WHERE uuid = @uuid AND name LIKE @name", mapOf("uuid" to "abc", "name" to "%Bolt%"))
        assertEquals("SELECT * FROM cards WHERE uuid = ? AND name LIKE ?", bound.sql)
        assertEquals(listOf("abc", "%Bolt%"), bound.args)
    }
}
