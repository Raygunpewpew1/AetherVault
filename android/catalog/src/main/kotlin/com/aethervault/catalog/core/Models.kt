package com.aethervault.catalog.core

import com.aethervault.catalog.constants.MtgConstants

data class CardLegalities(
    private val status: MutableMap<DeckFormat, LegalityStatus> = DeckFormat.entries.associateWith { LegalityStatus.NotLegal }.toMutableMap()
) {
    operator fun get(format: DeckFormat): LegalityStatus = status[format] ?: LegalityStatus.NotLegal
    operator fun set(format: DeckFormat, value: LegalityStatus) {
        status[format] = value
    }
    fun isLegalInFormat(format: DeckFormat): Boolean = this[format] == LegalityStatus.Legal
    fun copyLegalities(): CardLegalities = CardLegalities(status.toMutableMap())
}

data class CardRuling(val date: String, val text: String)

data class SetInfo(val code: String, val name: String)

data class SetBrowseRow(
    val code: String,
    val name: String,
    val releaseDate: String,
    val parentCode: String,
    val parentSetName: String,
    val isPartialPreview: Boolean,
    val cardCount: Int
)

data class ColorIdentity(private val colors: Set<MtgColor> = emptySet()) {
    val count: Int get() = colors.size
    fun contains(other: ColorIdentity): Boolean = colors.containsAll(other.colors)
    fun asString(): String = buildString {
        if (MtgColor.White in colors) append('W')
        if (MtgColor.Blue in colors) append('U')
        if (MtgColor.Black in colors) append('B')
        if (MtgColor.Red in colors) append('R')
        if (MtgColor.Green in colors) append('G')
    }

    companion object {
        fun fromString(raw: String?): ColorIdentity {
            if (raw.isNullOrBlank()) return ColorIdentity()
            val set = mutableSetOf<MtgColor>()
            raw.uppercase().forEach { c ->
                when (c) {
                    'W' -> set += MtgColor.White
                    'U' -> set += MtgColor.Blue
                    'B' -> set += MtgColor.Black
                    'R' -> set += MtgColor.Red
                    'G' -> set += MtgColor.Green
                }
            }
            return ColorIdentity(set)
        }
    }
}

data class Card(
    var uuid: String = "",
    var scryfallId: String = "",
    var scryfallOracleId: String = "",
    var name: String = "",
    var printedName: String = "",
    var manaCost: String = "",
    var cmc: Double = 0.0,
    var cardType: String = "",
    var text: String = "",
    var originalText: String = "",
    var flavorText: String = "",
    var rarity: CardRarity = CardRarity.Common,
    var cardKingdom: String = "",
    var cardKingdomFoil: String = "",
    var cardKingdomEtched: String = "",
    var cardmarket: String = "",
    var tcgplayer: String = "",
    var tcgplayerEtched: String = "",
    var setName: String = "",
    var setCode: String = "",
    var setReleaseDate: String = "",
    var number: String = "",
    var keyruneCode: String = "",
    var colors: String = "",
    var power: String = "",
    var toughness: String = "",
    var loyalty: String = "",
    var defense: String = "",
    var layout: CardLayout = CardLayout.Normal,
    var artist: String = "",
    var keywords: String = "",
    var producedMana: String = "",
    var subtypes: String = "",
    var supertypes: String = "",
    var isFoil: Boolean = false,
    var isNonFoil: Boolean = false,
    var isPromo: Boolean = false,
    var isReprint: Boolean = false,
    var isAlternative: Boolean = false,
    var isReserved: Boolean = false,
    var hasAlternativeDeckLimit: Boolean = false,
    var hasContentWarning: Boolean = false,
    var isFullArt: Boolean = false,
    var isFunny: Boolean = false,
    var isGameChanger: Boolean = false,
    var isOnlineOnly: Boolean = false,
    var isOversized: Boolean = false,
    var isRebalanced: Boolean = false,
    var isStorySpotlight: Boolean = false,
    var isTextless: Boolean = false,
    var isTimeshifted: Boolean = false,
    var otherFaceIds: String = "",
    var side: Char = 'a',
    var cardParts: String = "",
    var edhRecRank: Int = 0,
    var edhRecSaltiness: Double = 0.0,
    var watermark: String = "",
    var frameVersion: String = "",
    var frameEffects: String = "",
    var securityStamp: String = "",
    var legalities: CardLegalities = CardLegalities(),
    var rulings: List<CardRuling> = emptyList(),
    var relatedCards: List<String> = emptyList(),
    var finishes: String = "",
    var availability: String = "",
    var borderColor: String = "",
    var colorIdentity: String = "",
    var colorIndicator: String = "",
    var faceName: String = "",
    var language: String = "",
    var asciiName: String = "",
    var attractionLights: String = "",
    var faceFlavorName: String = "",
    var faceManaValue: Double = 0.0,
    var facePrintedName: String = "",
    var flavorName: String = "",
    var hand: String = "",
    var life: String = "",
    var promoTypes: String = "",
    var signature: String = "",
    var leadershipSkills: String = "",
    var sourceProducts: String = ""
) {
    val effectiveManaValue: Double get() = if (cmc > 0) cmc else faceManaValue
    val imageId: String get() = scryfallId.ifEmpty { uuid }
    val isCreature get() = cardType.contains(MtgConstants.CardTypeCreature, ignoreCase = true)
    val isLand get() = cardType.contains(MtgConstants.CardTypeLand, ignoreCase = true)
    val isBasicLand get() = cardType.contains(MtgConstants.CardTypeBasicLand, ignoreCase = true)
    val isArtifact get() = cardType.contains(MtgConstants.CardTypeArtifact, ignoreCase = true)
    val isEnchantment get() = cardType.contains(MtgConstants.CardTypeEnchantment, ignoreCase = true)
    val isInstant get() = cardType.contains(MtgConstants.CardTypeInstant, ignoreCase = true)
    val isSorcery get() = cardType.contains(MtgConstants.CardTypeSorcery, ignoreCase = true)
    val isPlaneswalker get() = cardType.contains(MtgConstants.CardTypePlaneswalker, ignoreCase = true)
    val isBattle get() = cardType.contains(MtgConstants.CardTypeBattle, ignoreCase = true)
    val isLegendary get() = cardType.contains(MtgConstants.CardTypeLegendary, ignoreCase = true)
    val isDoubleFaced get() = layout.isDoubleFaced()

    fun getColorIdentity(): ColorIdentity = ColorIdentity.fromString(colorIdentity.ifEmpty { colors })

    fun getCardTypeCategory(): String = when {
        isCreature -> MtgConstants.CardTypeCreature
        isLand -> MtgConstants.CardTypeLand
        isPlaneswalker -> MtgConstants.CardTypePlaneswalker
        isBattle -> MtgConstants.CardTypeBattle
        isArtifact -> MtgConstants.CardTypeArtifact
        isEnchantment -> MtgConstants.CardTypeEnchantment
        isInstant -> MtgConstants.CardTypeInstant
        isSorcery -> MtgConstants.CardTypeSorcery
        else -> MtgConstants.CardTypeOther
    }
}

data class OtherPrintingSummary(
    val uuid: String = "",
    val scryfallId: String = "",
    val setCode: String = "",
    val setName: String = "",
    val number: String = "",
    val rarity: CardRarity = CardRarity.Common,
    val setReleaseDate: String = "",
    val isCurrent: Boolean = false,
    val collectionQuantity: Int = 0,
    val isFoilOwned: Boolean = false,
    val isEtchedOwned: Boolean = false
) {
    val imageId: String get() = scryfallId.ifEmpty { uuid }
    val isOwned: Boolean get() = collectionQuantity > 0
}

data class ImportLookupRow(
    val uuid: String = "",
    val name: String = "",
    val faceName: String? = null,
    val setCode: String = "",
    val setName: String? = null,
    val number: String? = null,
    val scryfallId: String? = null,
    val asciiName: String? = null,
    val printingRank: Int = 0,
    val releaseDate: String? = null
)

data class MtgSearchPage(val cards: List<Card>, val totalCount: Int)

object ManaCostSymbols {
    fun enumerate(manaCost: String?): List<String> {
        if (manaCost.isNullOrEmpty()) return emptyList()
        val out = mutableListOf<String>()
        var i = 0
        while (i < manaCost.length) {
            if (manaCost[i] == '{') {
                val end = manaCost.indexOf('}', i)
                if (end > i) {
                    out += manaCost.substring(i + 1, end)
                    i = end + 1
                    continue
                }
            }
            i++
        }
        return out
    }
}

object ScryfallCdn {
    fun getImageUrl(
        uuid: String,
        size: ScryfallSize = ScryfallSize.Small,
        face: ScryfallFace = ScryfallFace.Front
    ): String {
        if (uuid.length < 2) return ""
        val sizeStr = when (size) {
            ScryfallSize.Small -> "small"
            ScryfallSize.Normal -> "normal"
            ScryfallSize.Large -> "large"
            ScryfallSize.Png -> "png"
            ScryfallSize.ArtCrop -> "art_crop"
            ScryfallSize.BorderCrop -> "border_crop"
        }
        val faceStr = if (face == ScryfallFace.Back) "back" else "front"
        val ext = if (size == ScryfallSize.Png) "png" else "jpg"
        return "https://cards.scryfall.io/$sizeStr/$faceStr/${uuid[0]}/${uuid[1]}/$uuid.$ext"
    }
}
