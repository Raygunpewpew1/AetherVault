package com.aethervault.catalog.core

data class SearchOptions(
    var nameFilter: String = "",
    var nameEqualsAny: MutableList<String> = mutableListOf(),
    var textFilter: String = "",
    var keywordsFilter: String = "",
    var artistFilter: String = "",
    var typeFilter: String = "",
    var subtypeFilter: String = "",
    var supertypeFilter: String = "",
    var colorFilter: String = "",
    var colorIdentityFilter: String = "",
    var rarityFilter: MutableList<CardRarity> = mutableListOf(),
    var setFilter: String = "",
    var cmcMin: Double = 0.0,
    var cmcMax: Double = 0.0,
    var cmcExact: Double = 0.0,
    var useCmcRange: Boolean = false,
    var useCmcExact: Boolean = false,
    var powerFilter: String = "",
    var toughnessFilter: String = "",
    var legalFormat: DeckFormat = DeckFormat.Standard,
    var useLegalFormat: Boolean = false,
    var primarySideOnly: Boolean = true,
    var noVariations: Boolean = false,
    var showAllPrintings: Boolean = false,
    var includeAllFaces: Boolean = false,
    var includeTokens: Boolean = false,
    var commanderOnly: Boolean = false,
    var gameChangerOnly: Boolean = false,
    var availabilityFilter: MutableList<String> = mutableListOf(),
    var layoutFilter: MutableList<CardLayout> = mutableListOf(),
    var finishesFilter: MutableList<String> = mutableListOf()
) {
    fun clear() {
        nameFilter = ""
        nameEqualsAny = mutableListOf()
        textFilter = ""
        keywordsFilter = ""
        artistFilter = ""
        typeFilter = ""
        subtypeFilter = ""
        supertypeFilter = ""
        colorFilter = ""
        colorIdentityFilter = ""
        rarityFilter = mutableListOf()
        setFilter = ""
        cmcMin = 0.0
        cmcMax = 0.0
        cmcExact = 0.0
        useCmcRange = false
        useCmcExact = false
        powerFilter = ""
        toughnessFilter = ""
        legalFormat = DeckFormat.Standard
        useLegalFormat = false
        primarySideOnly = true
        noVariations = false
        showAllPrintings = false
        includeAllFaces = false
        includeTokens = false
        commanderOnly = false
        gameChangerOnly = false
        availabilityFilter = mutableListOf()
        layoutFilter = mutableListOf()
        finishesFilter = mutableListOf()
    }

    val activeFilterCount: Int
        get() {
            var count = 0
            if (nameFilter.isNotBlank()) count++
            if (nameEqualsAny.isNotEmpty()) count++
            if (textFilter.isNotBlank()) count++
            if (keywordsFilter.isNotBlank()) count++
            if (typeFilter.isNotBlank() && !typeFilter.equals("Any", true)) count++
            if (subtypeFilter.isNotBlank()) count++
            if (supertypeFilter.isNotBlank()) count++
            if (colorFilter.isNotBlank()) count++
            if (colorIdentityFilter.isNotBlank()) count++
            if (rarityFilter.isNotEmpty()) count++
            if (setFilter.isNotBlank()) count++
            if (useCmcRange || useCmcExact) count++
            if (powerFilter.isNotBlank()) count++
            if (toughnessFilter.isNotBlank()) count++
            if (useLegalFormat) count++
            if (artistFilter.isNotBlank()) count++
            if (includeTokens) count++
            if (noVariations) count++
            if (showAllPrintings) count++
            if (!primarySideOnly || includeAllFaces) count++
            if (commanderOnly) count++
            if (gameChangerOnly) count++
            if (availabilityFilter.isNotEmpty()) count++
            if (layoutFilter.isNotEmpty()) count++
            if (finishesFilter.isNotEmpty()) count++
            return count
        }

    fun clone(): SearchOptions = copy(
        nameEqualsAny = nameEqualsAny.toMutableList(),
        rarityFilter = rarityFilter.toMutableList(),
        availabilityFilter = availabilityFilter.toMutableList(),
        layoutFilter = layoutFilter.toMutableList(),
        finishesFilter = finishesFilter.toMutableList()
    )

    companion object {
        fun default() = SearchOptions()
    }
}
