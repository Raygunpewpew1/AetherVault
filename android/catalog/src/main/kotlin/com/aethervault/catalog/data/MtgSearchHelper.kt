package com.aethervault.catalog.data

import com.aethervault.catalog.core.CardLayout
import com.aethervault.catalog.core.CardRarity
import com.aethervault.catalog.core.DeckFormat
import com.aethervault.catalog.core.LegalityStatus
import com.aethervault.catalog.core.toDbField
import com.aethervault.catalog.core.toDbString

class MtgSearchHelper {
    private var baseSql = ""
    private var includeAllFaces = false
    private var limitClause = ""
    private var offsetClause = ""
    private var orderByClause = ""
    private var collapseReprints = false
    private var paramCounter = 0
    private val params = linkedMapOf<String, Any?>()
    private val whereConditions = mutableListOf<String>()
    private var baseKind = BaseKind.None

    val isCollectionQuery get() = baseKind == BaseKind.Collection
    val isSetsQuery get() = baseKind == BaseKind.Sets
    val isCardTableQuery get() = baseKind == BaseKind.Cards || baseKind == BaseKind.CardsWithTokens
    var usedFts = false
        private set
    val collapseReprintsEnabled get() = collapseReprints

    fun build(): Pair<String, Map<String, Any?>> {
        ensureSideFilter()
        val sql = if (collapseReprints) buildCollapsedSelect(false) else getSql()
        return sql to params.toMap()
    }

    fun buildCount(): Pair<String, Map<String, Any?>> {
        ensureSideFilter()
        val countSql = if (collapseReprints) buildCollapsedCount() else SqlQueries.CountWrapper + getBaseWhereSql() + ")"
        return countSql to params.toMap()
    }

    fun buildWithResultTotal(): Pair<String, Map<String, Any?>> {
        check(isCardTableQuery) { "BuildWithResultTotal requires SearchCards (or cards+tokens)." }
        ensureSideFilter()
        val sql = if (collapseReprints) buildCollapsedSelect(true) else appendPaging(insertResultTotalWindowColumn(getBaseWhereSql()))
        return sql to params.toMap()
    }

    fun searchCards(includeTokens: Boolean = false) = apply {
        baseKind = if (includeTokens) BaseKind.CardsWithTokens else BaseKind.Cards
        baseSql = if (includeTokens) SqlQueries.BaseCardsAndTokens else SqlQueries.BaseCards
    }

    fun searchMyCollection() = apply {
        baseKind = BaseKind.Collection
        baseSql = SqlQueries.BaseCollection
    }

    fun searchSets() = apply {
        baseKind = BaseKind.Sets
        baseSql = SqlQueries.BaseSets
    }

    fun limit(count: Int) = apply { limitClause = SqlQueries.SqlLimit + count }
    fun offset(count: Int) = apply { offsetClause = SqlQueries.SqlOffset + count }
    fun orderBy(field: String, desc: Boolean = false) = apply {
        orderByClause = SqlQueries.SqlOrderBy + field
        if (desc) orderByClause += SqlQueries.SqlDesc
    }
    fun includeAllFaces(include: Boolean = true) = apply { includeAllFaces = include }
    fun collapseReprints(collapse: Boolean = true) = apply { collapseReprints = collapse }

    fun whereNameContains(name: String) = apply {
        val p = nextParam("Name")
        whereConditions += SqlQueries.CondName + p
        params[p] = "%$name%"
    }

    fun whereNameEqualsAny(exactNames: List<String>) = apply {
        val namePh = mutableListOf<String>()
        val facePh = mutableListOf<String>()
        exactNames.map { it.trim() }.filter { it.isNotEmpty() }.forEach { name ->
            val pName = nextParam("NameIn")
            val pFace = nextParam("FaceIn")
            namePh += "@$pName"
            facePh += "@$pFace"
            params[pName] = name
            params[pFace] = name
        }
        if (namePh.isNotEmpty()) {
            whereConditions += "((c.name IN (${namePh.joinToString(",")})) OR (c.faceName IN (${facePh.joinToString(",")})))"
        }
    }

    fun whereTextContains(text: String) = apply {
        val p = nextParam("Text")
        whereConditions += SqlQueries.CondText + p
        params[p] = "%$text%"
    }

    fun whereFts(query: String) = apply {
        if (query.isBlank()) return@apply
        val p = nextParam("Fts")
        whereConditions += SqlQueries.CondFtsMatchPrefix + p + ")"
        params[p] = query.trim().replace("\"", "\"\"")
        usedFts = true
    }

    fun orderByFtsRelevance() = apply { orderByClause = " " + SqlQueries.OrderByFtsRelevanceThenName }

    fun whereArtist(artist: String) = apply {
        val p = nextParam("Artist")
        whereConditions += SqlQueries.CondArtist + p
        params[p] = "%$artist%"
    }

    fun whereType(type: String) = apply {
        val p = nextParam("Type")
        whereConditions += SqlQueries.CondType + p
        params[p] = "%$type%"
    }

    fun whereSubtype(subtype: String) = apply {
        if (subtype.isEmpty()) return@apply
        val p = nextParam("Subtype")
        whereConditions += "c.subtypes LIKE @$p"
        params[p] = "%$subtype%"
    }

    fun whereSupertype(supertype: String) = apply {
        if (supertype.isEmpty()) return@apply
        val p = nextParam("Supertype")
        whereConditions += "c.supertypes LIKE @$p"
        params[p] = "%$supertype%"
    }

    fun whereColors(colors: String) = apply {
        if (colors.isBlank()) return@apply
        val conditions = mutableListOf<String>()
        colors.split(',').map { it.trim() }.filter { it.isNotEmpty() }.forEach { trimmed ->
            if (trimmed.equals("C", true)) {
                conditions += SqlQueries.CondColorless
            } else {
                val p = nextParam("Color$trimmed")
                conditions += SqlQueries.CondColors + p
                params[p] = "%$trimmed%"
            }
        }
        if (conditions.isNotEmpty()) whereConditions += "(" + conditions.joinToString(" OR ") + ")"
    }

    fun whereColorIdentityAny(colorCsv: String) = apply {
        if (colorCsv.isBlank()) return@apply
        val conditions = mutableListOf<String>()
        colorCsv.split(',').map { it.trim() }.filter { it.isNotEmpty() }.forEach { trimmed ->
            if (trimmed.equals("C", true)) {
                conditions += SqlQueries.CondColorIdentityColorless
            } else {
                val p = nextParam("ColorId$trimmed")
                conditions += "c.colorIdentity LIKE @$p"
                params[p] = "%$trimmed%"
            }
        }
        if (conditions.isNotEmpty()) whereConditions += "(" + conditions.joinToString(" OR ") + ")"
    }

    fun whereKeywordTermsAll(commaSeparatedTerms: String) = apply {
        if (commaSeparatedTerms.isBlank()) return@apply
        commaSeparatedTerms.split(',').map { it.trim() }.filter { it.isNotEmpty() }.forEach { term ->
            val t = term.lowercase()
            val json = nextParam("Kw")
            val plain = nextParam("KwPlain")
            params[json] = "%$t%"
            params[plain] = "%$t%"
            whereConditions += "((json_valid(c.keywords) = 1 AND EXISTS (SELECT 1 FROM json_each(c.keywords) WHERE LOWER(CAST(json_each.value AS TEXT)) LIKE @$json)) OR (LOWER(IFNULL(c.keywords, '')) LIKE @$plain))"
        }
    }

    fun whereCommanderOnly() = apply { whereConditions += SqlQueries.CondCommanderOnly }
    fun whereGameChangerOnly() = apply { whereConditions += SqlQueries.CondGameChangerOnly }
    fun whereRarity(rarities: List<CardRarity>) = apply { addInClause("rarity", rarities.map { it.toDbString() }, "Rarity") }
    fun whereSet(setCode: String) = apply { addInClause("setCode", listOf(setCode), "SetCode") }
    fun whereLayout(layouts: List<CardLayout>) = apply { addInClause("layout", layouts.map { it.toDbString() }, "Layout") }

    fun whereCmc(value: Double) = apply {
        val p = nextParam("CMC")
        whereConditions += SqlQueries.CondManaValue + p
        params[p] = value
    }

    fun whereCmcBetween(min: Double, max: Double) = apply {
        val p1 = nextParam("CMCMin")
        val p2 = nextParam("CMCMax")
        whereConditions += SqlQueries.CondManaValueBetween + p1 + " AND @" + p2
        params[p1] = min
        params[p2] = max
    }

    fun wherePower(power: String) = apply {
        val p = nextParam("Power")
        whereConditions += SqlQueries.CondPower + p
        params[p] = power
    }

    fun whereToughness(toughness: String) = apply {
        val p = nextParam("Toughness")
        whereConditions += SqlQueries.CondToughness + p
        params[p] = toughness
    }

    fun whereLegalIn(format: DeckFormat, status: LegalityStatus = LegalityStatus.Legal) = apply {
        val p = nextParam("Leg")
        whereConditions += "cl.${format.toDbField()} LIKE @$p"
        params[p] = status.toDbString()
    }

    fun whereNoVariations() = apply { whereConditions += SqlQueries.CondNoVariations }
    fun wherePrimarySideOnly() = apply { whereConditions += SqlQueries.CondSidePrimary }
    fun whereInCollection() = apply { whereConditions += SqlQueries.CondInCollection }

    fun whereAvailabilityAny(platforms: List<String>) = apply {
        val allowed = setOf("paper", "mtgo", "arena")
        val parts = mutableListOf<String>()
        platforms.map { it.trim().lowercase() }.filter { it in allowed }.forEach { p ->
            val value = nextParam("Avail")
            val jsonLike = nextParam("AvailLike")
            val csvLike = nextParam("AvailCsv")
            params[value] = p
            params[jsonLike] = "%\"$p\"%"
            params[csvLike] = "%,$p,%"
            parts += jsonQuotedOrCommaTokenMatch("c.availability", value, jsonLike, csvLike)
        }
        if (parts.isNotEmpty()) whereConditions += "(" + parts.joinToString(" OR ") + ")"
    }

    fun whereFinishesAny(finishes: List<String>) = apply {
        val allowed = setOf("nonfoil", "foil", "etched")
        val parts = mutableListOf<String>()
        finishes.map { it.trim().lowercase() }.filter { it in allowed }.forEach { p ->
            val value = nextParam("Finish")
            val jsonLike = nextParam("FinishLike")
            val csvLike = nextParam("FinishCsv")
            params[value] = p
            params[jsonLike] = "%\"$p\"%"
            params[csvLike] = "%,$p,%"
            parts += jsonQuotedOrCommaTokenMatch("c.finishes", value, jsonLike, csvLike)
        }
        if (parts.isNotEmpty()) whereConditions += "(" + parts.joinToString(" OR ") + ")"
    }

    private fun jsonQuotedOrCommaTokenMatch(columnPath: String, valueParam: String, jsonLikeParam: String, csvLikeParam: String): String {
        val csvNorm = "LOWER(REPLACE(TRIM(IFNULL($columnPath, '')), ' ', ''))"
        val csvWrapped = "',' || $csvNorm || ','"
        return "((json_valid($columnPath) = 1 AND EXISTS (SELECT 1 FROM json_each($columnPath) WHERE LOWER(TRIM(CAST(json_each.value AS TEXT))) = @$valueParam)) OR ($columnPath LIKE @$jsonLikeParam) OR ($csvWrapped LIKE @$csvLikeParam))"
    }

    private fun nextParam(fieldName: String): String {
        paramCounter++
        return "p$fieldName$paramCounter"
    }

    private fun addInClause(column: String, values: List<String>, paramBaseName: String) {
        val names = mutableListOf<String>()
        values.map { it.trim() }.filter { it.isNotEmpty() }.forEach { value ->
            val p = nextParam(paramBaseName)
            params[p] = value
            names += "@$p"
        }
        if (names.isNotEmpty()) whereConditions += "c.$column IN (${names.joinToString(",")})"
    }

    private fun getBaseWhereSql(): String {
        var sql = baseSql
        if (whereConditions.isNotEmpty()) sql += SqlQueries.SqlWhere + whereConditions.joinToString(SqlQueries.SqlAnd)
        return sql
    }

    private fun getSql() = appendPaging(getBaseWhereSql())

    private fun appendPaging(sqlIn: String): String {
        var sql = sqlIn
        if (orderByClause.isNotEmpty()) sql += " " + normalizeOrderByClause(orderByClause)
        if (limitClause.isNotEmpty()) sql += " $limitClause"
        if (offsetClause.isNotEmpty()) sql += offsetClause
        return sql
    }

    private fun insertResultTotalWindowColumn(baseWhereSql: String): String {
        val unionMark = "SELECT * FROM ("
        val u = baseWhereSql.indexOf(unionMark)
        if (u >= 0) {
            return baseWhereSql.substring(0, u) +
                "SELECT c.*, COUNT(*) OVER() AS ${SqlQueries.ResultTotalCountColumnName} FROM (" +
                baseWhereSql.substring(u + unionMark.length)
        }
        val fromIdx = baseWhereSql.indexOf("FROM cards c")
        if (fromIdx >= 0) {
            val nl = baseWhereSql.lastIndexOf('\n', fromIdx)
            if (nl >= 0) {
                return baseWhereSql.substring(0, nl) +
                    ", COUNT(*) OVER() AS ${SqlQueries.ResultTotalCountColumnName}" +
                    baseWhereSql.substring(nl)
            }
        }
        error("Could not insert result total window column; unexpected card search SQL shape.")
    }

    private fun buildCollapsedSelect(includeResultTotal: Boolean): String {
        val filtered = getBaseWhereSql()
        val totalColumn = if (includeResultTotal) ", COUNT(*) OVER() AS ${SqlQueries.ResultTotalCountColumnName}" else ""
        val sql = """
            WITH av_filtered AS (
            $filtered
            ),
            av_deduped AS (
              SELECT av_filtered.*,
                ROW_NUMBER() OVER (
                  PARTITION BY COALESCE(NULLIF(TRIM(av_filtered.scryfallOracleId), ''), av_filtered.uuid)
                  ORDER BY
                    CASE WHEN lower(COALESCE(av_filtered.language, '')) IN ('', 'english') THEN 0 ELSE 1 END,
                    CASE WHEN instr(lower(COALESCE(av_filtered.availability, '')), 'paper') > 0 THEN 0 ELSE 1 END,
                    av_filtered.setReleaseDate DESC NULLS LAST,
                    CASE WHEN COALESCE(av_filtered.edhrecRank, 0) > 0 THEN av_filtered.edhrecRank ELSE 999999999 END,
                    av_filtered.setCode DESC,
                    av_filtered.uuid
                ) AS av_oracle_rn
              FROM av_filtered
            )
            SELECT d.*$totalColumn
            FROM av_deduped d
            WHERE d.av_oracle_rn = 1
        """.trimIndent()
        return appendPaging(sql)
    }

    private fun buildCollapsedCount(): String {
        val filtered = getBaseWhereSql()
        return """
            WITH av_filtered AS (
            $filtered
            ),
            av_deduped AS (
              SELECT ROW_NUMBER() OVER (
                  PARTITION BY COALESCE(NULLIF(TRIM(av_filtered.scryfallOracleId), ''), av_filtered.uuid)
                  ORDER BY av_filtered.uuid
                ) AS av_oracle_rn
              FROM av_filtered
            )
            SELECT COUNT(*) AS cnt FROM av_deduped WHERE av_oracle_rn = 1
        """.trimIndent()
    }

    private fun normalizeOrderByClause(orderByClause: String) =
        if (collapseReprints) orderByClause.replace("c.", "") else orderByClause

    private fun ensureSideFilter() {
        if (includeAllFaces) return
        if (!getSql().contains("c.side")) whereConditions += SqlQueries.CondSidePrimary
    }

    private enum class BaseKind { None, Cards, CardsWithTokens, Collection, Sets }
}
