package com.aethervault.catalog.data

import com.aethervault.catalog.core.SearchOptions
import com.aethervault.catalog.services.OracleReprintCollapse

object SearchOptionsApplier {
    fun apply(helper: MtgSearchHelper, options: SearchOptions) {
        if (options.nameFilter.isNotEmpty()) helper.whereNameContains(options.nameFilter)
        if (options.nameEqualsAny.isNotEmpty()) helper.whereNameEqualsAny(options.nameEqualsAny)
        if (options.textFilter.isNotEmpty()) helper.whereTextContains(options.textFilter)
        if (options.keywordsFilter.isNotBlank()) helper.whereKeywordTermsAll(options.keywordsFilter)
        if (options.typeFilter.isNotEmpty() && !options.typeFilter.equals("Any", true)) helper.whereType(options.typeFilter)
        if (options.subtypeFilter.isNotEmpty()) helper.whereSubtype(options.subtypeFilter)
        if (options.supertypeFilter.isNotEmpty()) helper.whereSupertype(options.supertypeFilter)
        if (options.colorFilter.isNotEmpty()) helper.whereColors(options.colorFilter)
        if (options.colorIdentityFilter.isNotBlank()) helper.whereColorIdentityAny(options.colorIdentityFilter)
        if (options.rarityFilter.isNotEmpty()) helper.whereRarity(options.rarityFilter)
        if (options.setFilter.isNotEmpty()) helper.whereSet(options.setFilter)
        if (options.layoutFilter.isNotEmpty()) helper.whereLayout(options.layoutFilter)
        if (options.useCmcExact) helper.whereCmc(options.cmcExact)
        else if (options.useCmcRange) helper.whereCmcBetween(options.cmcMin, options.cmcMax)
        if (options.powerFilter.isNotEmpty()) helper.wherePower(options.powerFilter)
        if (options.toughnessFilter.isNotEmpty()) helper.whereToughness(options.toughnessFilter)
        if (options.useLegalFormat) helper.whereLegalIn(options.legalFormat)
        if (options.artistFilter.isNotEmpty()) helper.whereArtist(options.artistFilter)
        if (options.primarySideOnly) helper.wherePrimarySideOnly() else helper.includeAllFaces()
        if (options.noVariations) helper.whereNoVariations()
        if (options.includeAllFaces) helper.includeAllFaces()
        if (options.commanderOnly) helper.whereCommanderOnly()
        if (options.gameChangerOnly) helper.whereGameChangerOnly()
        if (options.availabilityFilter.isNotEmpty()) helper.whereAvailabilityAny(options.availabilityFilter)
        if (options.finishesFilter.isNotEmpty()) helper.whereFinishesAny(options.finishesFilter)
        if (OracleReprintCollapse.shouldApply(options, helper.isCollectionQuery)) helper.collapseReprints()
    }
}
