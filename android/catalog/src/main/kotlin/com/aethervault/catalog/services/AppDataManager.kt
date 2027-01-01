package com.aethervault.catalog.services

import com.aethervault.catalog.constants.MtgConstants
import java.io.File
import java.net.HttpURLConnection
import java.net.URI
import java.util.zip.ZipInputStream

class AppDataManager(private val appDataDir: File) {
    var onProgress: ((String, Int) -> Unit)? = null

    init {
        appDataDir.mkdirs()
    }

    fun mtgDatabasePath() = File(appDataDir, MtgConstants.FileAllPrintings)
    fun collectionDatabasePath() = File(appDataDir, MtgConstants.FileCollectionDb)
    fun pricesDatabasePath() = File(appDataDir, MtgConstants.FilePricesDb)
    fun versionFile() = File(appDataDir, "main_db_version.txt")
    fun logFile() = File(appDataDir, "mtgfetch.log")

    fun hasValidMtgDatabase(): Boolean {
        val db = mtgDatabasePath()
        return db.exists() && db.length() >= 1_000_000
    }

    fun localVersion(): String = versionFile().takeIf { it.exists() }?.readText()?.trim().orEmpty()

    fun downloadDatabase(force: Boolean = false, cancelled: () -> Boolean = { false }): Boolean {
        if (!force && hasValidMtgDatabase()) return true
        onProgress?.invoke("Downloading card database…", 5)
        val zip = File(appDataDir, MtgConstants.FileAllPrintingsZip)
        downloadTo(MtgConstants.DatabaseDownloadUrl, zip, cancelled)
        if (cancelled()) return false
        onProgress?.invoke("Extracting database…", 80)
        val temp = File(appDataDir, "AllPrintings.sqlite.tmp")
        unzipSqlite(zip, temp)
        if (temp.length() < 1_000_000) error("Downloaded database is too small.")
        val dest = mtgDatabasePath()
        if (dest.exists()) dest.delete()
        check(temp.renameTo(dest)) { "Could not replace MTG database." }
        zip.delete()
        versionFile().writeText(System.currentTimeMillis().toString())
        onProgress?.invoke("Database ready", 100)
        return true
    }

    fun downloadPrices(cancelled: () -> Boolean = { false }): Boolean {
        onProgress?.invoke("Downloading prices…", 10)
        val zip = File(appDataDir, "AetherVault_Prices.sqlite.zip")
        downloadTo(MtgConstants.PricesBundleDownloadUrl, zip, cancelled)
        val temp = File(appDataDir, "prices.sqlite.tmp")
        unzipSqlite(zip, temp)
        val dest = pricesDatabasePath()
        if (dest.exists()) dest.delete()
        check(temp.renameTo(dest)) { "Could not replace prices database." }
        zip.delete()
        onProgress?.invoke("Prices ready", 100)
        return true
    }

    private fun downloadTo(url: String, dest: File, cancelled: () -> Boolean) {
        val conn = (URI(url).toURL().openConnection() as HttpURLConnection).apply {
            instanceFollowRedirects = true
            connectTimeout = 30_000
            readTimeout = 300_000
            setRequestProperty("User-Agent", MtgConstants.ScryfallUserAgent)
        }
        conn.inputStream.use { input ->
            dest.outputStream().use { output ->
                val buf = ByteArray(81920)
                var read: Int
                var total = 0L
                val length = conn.contentLengthLong.coerceAtLeast(1)
                while (input.read(buf).also { read = it } > 0) {
                    if (cancelled()) return
                    output.write(buf, 0, read)
                    total += read
                    val pct = (10 + (total * 60 / length)).toInt().coerceAtMost(75)
                    onProgress?.invoke("Downloading…", pct)
                }
            }
        }
        conn.disconnect()
    }

    private fun unzipSqlite(zip: File, dest: File) {
        ZipInputStream(zip.inputStream().buffered()).use { zis ->
            var entry = zis.nextEntry
            while (entry != null) {
                if (!entry.isDirectory && entry.name.endsWith(".sqlite", true)) {
                    dest.outputStream().use { zis.copyTo(it) }
                    return
                }
                entry = zis.nextEntry
            }
        }
        error("Zip did not contain a sqlite file.")
    }
}
