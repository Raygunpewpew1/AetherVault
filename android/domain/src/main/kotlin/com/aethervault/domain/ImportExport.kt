package com.aethervault.domain

import com.aethervault.catalog.core.ImportLookupRow
import com.aethervault.catalog.data.ICardRepository

enum class DeckImportKind { Csv, Txt }

object DeckImportFormatSniffer {
    const val MaxDeckImportBytes = 15 * 1024 * 1024

    fun sniff(text: String): DeckImportKind {
        val header = text.lineSequence().firstOrNull().orEmpty().lowercase()
        return if (header.contains("name") && (header.contains("quantity") || header.contains("count") || header.contains(","))) {
            DeckImportKind.Csv
        } else DeckImportKind.Txt
    }
}

data class ParsedDeckLine(val quantity: Int, val name: String, val setCode: String? = null, val number: String? = null, val section: String = DeckCardSections.Main)

object DeckTxtFormat {
    fun parse(text: String): List<ParsedDeckLine> {
        var section = DeckCardSections.Main
        val lines = mutableListOf<ParsedDeckLine>()
        text.lineSequence().forEach { raw ->
            val line = raw.trim()
            if (line.isEmpty() || line.startsWith("//") || line.startsWith("#")) return@forEach
            val lower = line.lowercase()
            when {
                lower.startsWith("sideboard") -> { section = DeckCardSections.Sideboard; return@forEach }
                lower.startsWith("commander") -> { section = DeckCardSections.Commander; return@forEach }
                lower == "deck" || lower.startsWith("main") -> { section = DeckCardSections.Main; return@forEach }
            }
            val match = Regex("""^(\d+)\s*[xX]?\s+(.+)$""").find(line) ?: return@forEach
            val qty = match.groupValues[1].toInt()
            var rest = match.groupValues[2].trim()
            var set: String? = null
            var number: String? = null
            val setMatch = Regex("""\(([A-Za-z0-9]+)\)\s*(\S+)?$""").find(rest)
            if (setMatch != null) {
                set = setMatch.groupValues[1]
                number = setMatch.groupValues[2].ifBlank { null }
                rest = rest.removeRange(setMatch.range).trim()
            }
            lines += ParsedDeckLine(qty, rest, set, number, section)
        }
        return lines
    }

    fun format(name: String, cards: List<Pair<Int, String>>): String = buildString {
        appendLine("// $name")
        cards.forEach { (qty, cardName) -> appendLine("$qty $cardName") }
    }
}

object DeckCsvV1 {
    fun parse(text: String): List<ParsedDeckLine> {
        val rows = text.lineSequence().filter { it.isNotBlank() }.toList()
        if (rows.isEmpty()) return emptyList()
        val header = rows.first().split(',').map { it.trim().lowercase() }
        val nameIdx = header.indexOfFirst { it == "name" || it == "card" }.takeIf { it >= 0 } ?: 0
        val qtyIdx = header.indexOfFirst { it.contains("qty") || it.contains("quantity") || it == "count" }.takeIf { it >= 0 } ?: 1
        val setIdx = header.indexOfFirst { it.contains("set") }
        return rows.drop(1).mapNotNull { line ->
            val cols = line.split(',')
            val name = cols.getOrNull(nameIdx)?.trim()?.trim('"').orEmpty()
            if (name.isEmpty()) return@mapNotNull null
            val qty = cols.getOrNull(qtyIdx)?.trim()?.toIntOrNull() ?: 1
            val set = if (setIdx >= 0) cols.getOrNull(setIdx)?.trim()?.trim('"') else null
            ParsedDeckLine(qty, name, set)
        }
    }
}

class CardImportResolver(private val cards: ICardRepository) {
    suspend fun resolve(lines: List<ParsedDeckLine>): Pair<List<Pair<ParsedDeckLine, String>>, List<String>> {
        val lookup = cards.getImportLookupRows()
        val resolved = mutableListOf<Pair<ParsedDeckLine, String>>()
        val missing = mutableListOf<String>()
        lines.forEach { line ->
            val uuid = find(lookup, line)
            if (uuid == null) missing += line.name else resolved += line to uuid
        }
        return resolved to missing
    }

    private fun find(lookup: List<ImportLookupRow>, line: ParsedDeckLine): String? {
        val name = line.name
        val candidates = lookup.filter {
            it.name.equals(name, true) || it.faceName.equals(name, true) || it.asciiName.equals(name, true)
        }
        if (candidates.isEmpty()) return null
        val setFiltered = if (!line.setCode.isNullOrBlank()) candidates.filter { it.setCode.equals(line.setCode, true) } else candidates
        val numbered = if (!line.number.isNullOrBlank()) setFiltered.filter { it.number.equals(line.number, true) } else setFiltered
        return numbered.minWithOrNull(compareBy<ImportLookupRow> { it.printingRank }.thenByDescending { it.releaseDate.orEmpty() })?.uuid
            ?: setFiltered.firstOrNull()?.uuid
            ?: candidates.first().uuid
    }
}

class DeckImporter(
    private val decks: IDeckRepository,
    private val resolver: CardImportResolver,
    private val builder: DeckBuilderService
) {
    suspend fun importIntoNewDeck(name: String, format: String, text: String): Pair<Int, List<String>> {
        val kind = DeckImportFormatSniffer.sniff(text)
        val lines = if (kind == DeckImportKind.Csv) DeckCsvV1.parse(text) else DeckTxtFormat.parse(text)
        val (resolved, missing) = resolver.resolve(lines)
        val deckId = builder.createDeck(name, format)
        resolved.forEach { (line, uuid) ->
            decks.addCardToDeck(DeckCardEntity(deckId, uuid, line.quantity, line.section))
        }
        return deckId to missing
    }
}

class CollectionImporter(private val collection: ICollectionRepository, private val resolver: CardImportResolver) {
    suspend fun importCsv(text: String): Pair<Int, List<String>> {
        val lines = DeckCsvV1.parse(text)
        val (resolved, missing) = resolver.resolve(lines)
        resolved.forEach { (line, uuid) -> collection.addCard(uuid, line.quantity) }
        return resolved.size to missing
    }
}

class DeckExporter(private val decks: IDeckRepository, private val cards: ICardRepository) {
    suspend fun exportTxt(deckId: Int): String {
        val deck = decks.getDeck(deckId) ?: return ""
        val rows = decks.getDeckCards(deckId)
        val loaded = cards.getCards(rows.map { it.cardId })
        return DeckTxtFormat.format(deck.name, rows.map { it.quantity to (loaded[it.cardId]?.name ?: it.cardId) })
    }
}
