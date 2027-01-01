package com.aethervault.mobile

import android.database.Cursor
import android.database.sqlite.SQLiteDatabase
import com.aethervault.catalog.data.SqlRow
import com.aethervault.catalog.data.SqliteOpener
import com.aethervault.catalog.data.SqliteSession
import com.aethervault.catalog.data.bindNamed

class AndroidSqliteOpener : SqliteOpener {
    override fun open(path: String, readOnly: Boolean): SqliteSession {
        val flags = if (readOnly) SQLiteDatabase.OPEN_READONLY else SQLiteDatabase.OPEN_READWRITE or SQLiteDatabase.CREATE_IF_NECESSARY
        val db = SQLiteDatabase.openDatabase(path, null, flags)
        db.rawQuery("PRAGMA busy_timeout=5000", null).close()
        if (!readOnly) db.rawQuery("PRAGMA foreign_keys=ON", null).close()
        return AndroidSqliteSession(db)
    }
}

private class AndroidSqliteSession(private val db: SQLiteDatabase) : SqliteSession {
    override fun exec(sql: String, params: Map<String, Any?>) {
        val bound = bindNamed(sql, params)
        if (bound.args.isEmpty()) db.execSQL(bound.sql)
        else db.execSQL(bound.sql, bound.args.map { bindValue(it) }.toTypedArray())
    }

    override fun <T> query(sql: String, params: Map<String, Any?>, mapper: (SqlRow) -> T): List<T> {
        val bound = bindNamed(sql, params)
        val args = bound.args.map { bindValue(it)?.toString() }.toTypedArray()
        db.rawQuery(bound.sql, args).use { cursor ->
            val out = mutableListOf<T>()
            while (cursor.moveToNext()) out += mapper(snapshotRow(cursor))
            return out
        }
    }

    override fun queryScalarLong(sql: String, params: Map<String, Any?>): Long {
        val bound = bindNamed(sql, params)
        db.rawQuery(bound.sql, bound.args.map { bindValue(it)?.toString() }.toTypedArray()).use { cursor ->
            return if (cursor.moveToFirst()) cursor.getLong(0) else 0L
        }
    }

    override fun <T> transaction(block: () -> T): T {
        db.beginTransaction()
        return try {
            val result = block()
            db.setTransactionSuccessful()
            result
        } finally {
            db.endTransaction()
        }
    }

    override fun close() = db.close()

    private fun bindValue(value: Any?): Any? = when (value) {
        is Boolean -> if (value) 1 else 0
        else -> value
    }
}

private fun snapshotRow(cursor: Cursor): SqlRow {
    val values = LinkedHashMap<String, Any?>(cursor.columnCount)
    for (i in 0 until cursor.columnCount) {
        values[cursor.getColumnName(i)] = if (cursor.isNull(i)) null else when (cursor.getType(i)) {
            Cursor.FIELD_TYPE_INTEGER -> cursor.getLong(i)
            Cursor.FIELD_TYPE_FLOAT -> cursor.getDouble(i)
            Cursor.FIELD_TYPE_BLOB -> cursor.getBlob(i)
            else -> cursor.getString(i)
        }
    }
    return MapSqlRow(values)
}

private class MapSqlRow(private val values: Map<String, Any?>) : SqlRow {
    override fun has(column: String) = lookup(column) != Missing
    override fun str(column: String): String {
        val value = lookup(column)
        return if (value == null || value === Missing) "" else value.toString()
    }
    override fun int(column: String): Int = when (val value = lookup(column)) {
        null, Missing -> 0
        is Number -> value.toInt()
        else -> value.toString().toIntOrNull() ?: 0
    }
    override fun long(column: String): Long = when (val value = lookup(column)) {
        null, Missing -> 0L
        is Number -> value.toLong()
        else -> value.toString().toLongOrNull() ?: 0L
    }
    override fun dbl(column: String): Double = when (val value = lookup(column)) {
        null, Missing -> 0.0
        is Number -> value.toDouble()
        else -> value.toString().toDoubleOrNull() ?: 0.0
    }
    private fun lookup(column: String): Any? {
        if (values.containsKey(column)) return values[column]
        val match = values.entries.firstOrNull { it.key.equals(column, true) } ?: return Missing
        return match.value
    }
    private companion object {
        val Missing = Any()
    }
}
