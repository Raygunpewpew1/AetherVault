package com.aethervault.catalog.data

import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.CardLegalities
import com.aethervault.catalog.core.DeckFormat
import com.aethervault.catalog.core.parseCardLayout
import com.aethervault.catalog.core.parseCardRarity
import com.aethervault.catalog.core.parseLegalityStatus
import com.aethervault.catalog.core.toDbField

object CardMapper {
    fun mapCard(row: SqlRow): Card {
        val card = Card()
        card.uuid = row.str("uuid")
        card.scryfallId = row.str("scryfallId")
        card.scryfallOracleId = row.str("scryfallOracleId")
        card.name = row.str("name")
        card.asciiName = row.str("asciiName")
        card.printedName = row.str("printedName")
        card.manaCost = row.str("manaCost")
        card.cardType = row.str("type")
        card.text = row.str("text")
        card.originalText = row.str("originalText")
        card.flavorText = row.str("flavorText")
        card.flavorName = row.str("flavorName")
        card.colors = cleanJsonArray(row.str("colors"))
        card.colorIdentity = cleanJsonArray(row.str("colorIdentity"))
        card.colorIndicator = cleanJsonArray(row.str("colorIndicator"))
        card.keywords = cleanJsonArray(row.str("keywords"))
        card.producedMana = cleanJsonArray(row.str("producedMana"))
        card.subtypes = cleanJsonArray(row.str("subtypes"))
        card.supertypes = cleanJsonArray(row.str("supertypes"))
        card.otherFaceIds = cleanJsonArray(row.str("otherFaceIds"))
        card.frameEffects = cleanJsonArray(row.str("frameEffects"))
        card.promoTypes = cleanJsonArray(row.str("promoTypes"))
        card.finishes = cleanJsonArray(row.str("finishes"))
        card.availability = cleanJsonArray(row.str("availability"))
        card.attractionLights = cleanJsonArray(row.str("attractionLights"))
        card.relatedCards = parseJsonArrayToStrings(row.str("relatedCards"))
        card.cardParts = row.str("cardParts")
        card.power = row.str("power")
        card.toughness = row.str("toughness")
        card.loyalty = row.str("loyalty")
        card.defense = row.str("defense")
        card.hand = row.str("hand")
        card.life = row.str("life")
        card.faceName = row.str("faceName")
        card.faceFlavorName = row.str("faceFlavorName")
        card.facePrintedName = row.str("facePrintedName")
        card.watermark = row.str("watermark")
        card.frameVersion = row.str("frameVersion")
        card.securityStamp = row.str("securityStamp")
        card.signature = row.str("signature")
        card.artist = row.str("artist")
        card.borderColor = row.str("borderColor")
        card.language = row.str("language")
        card.leadershipSkills = row.str("leadershipSkills")
        card.sourceProducts = row.str("sourceProducts")
        card.setCode = row.str("setCode")
        card.setName = row.str("setName")
        card.setReleaseDate = row.str("setReleaseDate")
        card.number = row.str("number")
        card.keyruneCode = row.str("keyruneCode").ifEmpty { card.setCode }
        card.cmc = row.dbl("manaValue")
        card.faceManaValue = row.dbl("faceManaValue")
        card.edhRecRank = row.int("edhrecRank")
        card.edhRecSaltiness = row.dbl("edhrecSaltiness")
        card.isFoil = if (row.has("hasFoil")) row.int("hasFoil") == 1 else finishesHas(card.finishes, "foil")
        card.isNonFoil = if (row.has("hasNonFoil")) row.int("hasNonFoil") == 1 else finishesHas(card.finishes, "nonfoil")
        card.isPromo = row.int("isPromo") == 1
        card.isReprint = row.int("isReprint") == 1
        card.isAlternative = row.int("isAlternative") == 1
        card.isReserved = row.int("isReserved") == 1
        card.isFullArt = row.int("isFullArt") == 1
        card.isFunny = row.int("isFunny") == 1
        card.isOnlineOnly = row.int("isOnlineOnly") == 1
        card.isOversized = row.int("isOversized") == 1
        card.isRebalanced = row.int("isRebalanced") == 1
        card.isStorySpotlight = row.int("isStorySpotlight") == 1
        card.isTextless = row.int("isTextless") == 1
        card.isTimeshifted = row.int("isTimeshifted") == 1
        card.isGameChanger = row.int("isGameChanger") == 1
        card.hasAlternativeDeckLimit = row.int("hasAlternativeDeckLimit") == 1
        card.hasContentWarning = row.int("hasContentWarning") == 1
        card.rarity = parseCardRarity(row.str("rarity"))
        card.layout = parseCardLayout(row.str("layout"))
        val side = row.str("side")
        card.side = if (side.isEmpty()) 'a' else side[0]
        card.legalities = CardLegalities()
        DeckFormat.entries.forEach { fmt ->
            val legality = row.str(fmt.toDbField())
            if (legality.isNotEmpty()) card.legalities[fmt] = parseLegalityStatus(legality)
        }
        card.cardKingdom = row.str("cardKingdom")
        card.cardKingdomFoil = row.str("cardKingdomFoil")
        card.cardKingdomEtched = row.str("cardKingdomEtched")
        card.cardmarket = row.str("cardmarket")
        card.tcgplayer = row.str("tcgplayer")
        card.tcgplayerEtched = row.str("tcgplayerEtched")
        return card
    }

    fun cleanJsonArray(json: String?): String {
        if (json.isNullOrEmpty() || json == "[]") return ""
        val trimmed = json.trim()
        if (!trimmed.startsWith("[")) return json
        return trimmed.removePrefix("[").removeSuffix("]")
            .split(',')
            .map { it.trim().trim('"') }
            .filter { it.isNotEmpty() }
            .joinToString(",")
    }

    fun parseJsonArrayToStrings(json: String?): List<String> {
        if (json.isNullOrBlank() || json == "[]") return emptyList()
        val trimmed = json.trim()
        if (!trimmed.startsWith("[")) {
            return json.split(',').map { it.trim() }.filter { it.isNotEmpty() }
        }
        return trimmed.removePrefix("[").removeSuffix("]")
            .split(',')
            .map { it.trim().trim('"') }
            .filter { it.isNotEmpty() }
    }

    fun parseOtherFaceIds(value: String?): List<String> {
        val parsed = parseJsonArrayToStrings(value)
        if (parsed.isNotEmpty()) return parsed
        if (value.isNullOrBlank() || value.trim() == "[]") return emptyList()
        return value.split(',').map { it.trim() }.filter { it.isNotEmpty() }
    }

    private fun finishesHas(csv: String, token: String) =
        csv.split(',').map { it.trim() }.any { it.equals(token, true) }
}
