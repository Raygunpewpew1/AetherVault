package com.aethervault.catalog.data

data class BoundSql(val sql: String, val args: List<Any?>)

fun bindNamed(sql: String, params: Map<String, Any?>): BoundSql {
    if (params.isEmpty() && !sql.contains('@')) return BoundSql(sql, emptyList())
    val args = mutableListOf<Any?>()
    val out = StringBuilder()
    var i = 0
    while (i < sql.length) {
        val c = sql[i]
        if (c == '@' && i + 1 < sql.length && (sql[i + 1].isLetter() || sql[i + 1] == '_')) {
            var j = i + 1
            while (j < sql.length && (sql[j].isLetterOrDigit() || sql[j] == '_')) j++
            val name = sql.substring(i + 1, j)
            val key = params.keys.firstOrNull { it.equals(name, ignoreCase = true) }
                ?: params.keys.firstOrNull { it.equals("@$name", ignoreCase = true) }
            args += if (key != null) params[key] else params[name]
            out.append('?')
            i = j
        } else {
            out.append(c)
            i++
        }
    }
    return BoundSql(out.toString(), args)
}

interface SqlRow {
    fun has(column: String): Boolean
    fun str(column: String): String
    fun int(column: String): Int
    fun long(column: String): Long
    fun dbl(column: String): Double
    fun boolInt(column: String): Boolean = int(column) == 1
}

interface SqliteSession : AutoCloseable {
    fun exec(sql: String, params: Map<String, Any?> = emptyMap())
    fun <T> query(sql: String, params: Map<String, Any?> = emptyMap(), mapper: (SqlRow) -> T): List<T>
    fun queryScalarLong(sql: String, params: Map<String, Any?> = emptyMap()): Long
    fun <T> transaction(block: () -> T): T
}

fun interface SqliteOpener {
    fun open(path: String, readOnly: Boolean): SqliteSession
}

class JdbcSqliteOpener : SqliteOpener {
    override fun open(path: String, readOnly: Boolean): SqliteSession {
        Class.forName("org.sqlite.JDBC")
        val normalized = path.replace('\\', '/')
        val conn = java.sql.DriverManager.getConnection("jdbc:sqlite:$normalized")
        conn.createStatement().use { st ->
            st.execute("PRAGMA busy_timeout=5000")
            if (readOnly) st.execute("PRAGMA query_only=ON")
            if (!readOnly) st.execute("PRAGMA foreign_keys=ON")
        }
        return JdbcSqliteSession(conn)
    }
}

private class JdbcSqliteSession(private val conn: java.sql.Connection) : SqliteSession {
    override fun exec(sql: String, params: Map<String, Any?>) {
        val bound = bindNamed(sql, params)
        conn.prepareStatement(bound.sql).use { ps ->
            bind(ps, bound.args)
            ps.execute()
        }
    }

    override fun <T> query(sql: String, params: Map<String, Any?>, mapper: (SqlRow) -> T): List<T> {
        val bound = bindNamed(sql, params)
        conn.prepareStatement(bound.sql).use { ps ->
            bind(ps, bound.args)
            ps.executeQuery().use { rs ->
                val row = JdbcSqlRow(rs)
                val out = mutableListOf<T>()
                while (rs.next()) out += mapper(row)
                return out
            }
        }
    }

    override fun queryScalarLong(sql: String, params: Map<String, Any?>): Long {
        val bound = bindNamed(sql, params)
        conn.prepareStatement(bound.sql).use { ps ->
            bind(ps, bound.args)
            ps.executeQuery().use { rs ->
                return if (rs.next()) rs.getLong(1) else 0L
            }
        }
    }

    override fun <T> transaction(block: () -> T): T {
        val previous = conn.autoCommit
        conn.autoCommit = false
        return try {
            val result = block()
            conn.commit()
            result
        } catch (t: Throwable) {
            conn.rollback()
            throw t
        } finally {
            conn.autoCommit = previous
        }
    }

    override fun close() {
        conn.close()
    }

    private fun bind(ps: java.sql.PreparedStatement, args: List<Any?>) {
        args.forEachIndexed { index, value ->
            when (value) {
                null -> ps.setObject(index + 1, null)
                is Boolean -> ps.setInt(index + 1, if (value) 1 else 0)
                else -> ps.setObject(index + 1, value)
            }
        }
    }

    private fun itName(row: SqlRow): String = "cnt"
}

private class JdbcSqlRow(private val rs: java.sql.ResultSet) : SqlRow {
    override fun has(column: String): Boolean {
        val meta = rs.metaData
        for (i in 1..meta.columnCount) {
            if (meta.getColumnLabel(i).equals(column, ignoreCase = true) ||
                meta.getColumnName(i).equals(column, ignoreCase = true)
            ) return true
        }
        return false
    }

    override fun str(column: String): String {
        if (!has(column)) return ""
        return rs.getString(column) ?: ""
    }

    override fun int(column: String): Int {
        if (!has(column) || rs.getObject(column) == null) return 0
        return rs.getInt(column)
    }

    override fun long(column: String): Long {
        if (!has(column) || rs.getObject(find(column)) == null) {
            val meta = rs.metaData
            return if (meta.columnCount >= 1 && rs.getObject(1) != null) rs.getLong(1) else 0L
        }
        return rs.getLong(find(column))
    }

    override fun dbl(column: String): Double {
        if (!has(column) || rs.getObject(column) == null) return 0.0
        return rs.getDouble(column)
    }

    private fun find(column: String): String {
        val meta = rs.metaData
        for (i in 1..meta.columnCount) {
            val label = meta.getColumnLabel(i)
            if (label.equals(column, true)) return label
        }
        return column
    }
}
