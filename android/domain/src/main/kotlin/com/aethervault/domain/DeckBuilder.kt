package com.aethervault.domain

import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.ColorIdentity
import com.aethervault.catalog.core.DeckFormat
import com.aethervault.catalog.core.LegalityStatus
import com.aethervault.catalog.core.isCommanderLikeRules
import com.aethervault.catalog.core.parseDeckFormat
import com.aethervault.catalog.core.toDisplayName
import com.aethervault.catalog.data.ICardRepository

enum class ValidationLevel { Success, Warning, Error }

data class ValidationResult(
    val level: ValidationLevel,
    val message: String = "",
    val detailLines: List<String> = emptyList()
) {
    val isSuccess get() = level == ValidationLevel.Success
    companion object {
        fun success() = ValidationResult(ValidationLevel.Success)
        fun error(message: String) = ValidationResult(ValidationLevel.Error, message, listOf(message))
        fun warning(message: String) = ValidationResult(ValidationLevel.Warning, message, listOf(message))
    }
}

object DeckValidationConstants {
    const val MaxOffendingNamesInMessage = 5
    const val RelentlessOracleTextFragment = "A deck can have any number of cards named"
    const val CanBeYourCommanderOracleTextFragment = "can be your commander"
    const val CommanderLikeDeckTargetCards = 100
    const val MinMainConstructedDeck = 60
    const val MaxConstructedSideboardCards = 15
}

object DeckFormatRules {
    fun isCommanderLike(format: DeckFormat) = format.isCommanderLikeRules()
    fun maxNonBasicCopies(format: DeckFormat) = if (isCommanderLike(format)) 1 else 4
    fun usesConstructedSideboardCap(format: DeckFormat) = format in setOf(
        DeckFormat.Standard, DeckFormat.Modern, DeckFormat.Pioneer, DeckFormat.Legacy, DeckFormat.Vintage,
        DeckFormat.Historic, DeckFormat.Timeless
    )
    fun minMainDeckCardsForConstructedWarning(format: DeckFormat) =
        if (usesConstructedSideboardCap(format)) DeckValidationConstants.MinMainConstructedDeck else 0
}

class DeckValidator(private val cards: ICardRepository) {
    suspend fun validateCardAddition(
        deck: DeckEntity,
        card: Card,
        quantityToAdd: Int,
        currentCards: List<DeckCardEntity>,
        skipLegalityCheck: Boolean = false,
        targetSection: String? = null
    ): ValidationResult {
        val format = parseDeckFormat(deck.format)
        if (!skipLegalityCheck) {
            var handledVintage = false
            if (format == DeckFormat.Vintage && card.legalities[DeckFormat.Vintage] == LegalityStatus.Restricted) {
                val currentQty = currentCards.filter { it.cardId == card.uuid }.sumOf { it.quantity }
                if (currentQty + quantityToAdd > 1) {
                    return ValidationResult.error("Card '${card.name}' is Restricted in Vintage (Max 1).")
                }
                handledVintage = true
            }
            if (!handledVintage && !card.legalities.isLegalInFormat(format)) {
                return ValidationResult.error("Card '${card.name}' is not legal in ${format.toDisplayName()}.")
            }
        }
        val existing = currentCards.filter { it.cardId == card.uuid }.sumOf { it.quantity }
        val total = existing + quantityToAdd
        val maxCopies = DeckFormatRules.maxNonBasicCopies(format)
        val relentless = card.text.contains(DeckValidationConstants.RelentlessOracleTextFragment, true)
        if (!card.isBasicLand && !relentless && total > maxCopies) {
            return ValidationResult.error("Cannot have more than $maxCopies copies of '${card.name}' in ${format.toDisplayName()}.")
        }
        val skipColor = skipLegalityCheck && targetSection.equals(DeckCardSections.Commander, true)
        if (!skipColor && DeckFormatRules.isCommanderLike(format) && deck.commanderId.isNotEmpty()) {
            val commander = cards.getCardDetails(deck.commanderId)
            val identity = commander.getColorIdentity()
            if (!identity.contains(card.getColorIdentity())) {
                return ValidationResult.error("Card '${card.name}' (${card.getColorIdentity().asString()}) is outside commander's color identity (${identity.asString()}).")
            }
        }
        return ValidationResult.success()
    }

    fun validateCommander(card: Card, format: DeckFormat): ValidationResult {
        if (!DeckFormatRules.isCommanderLike(format)) {
            return ValidationResult.error("Commanders are only valid in Commander-like formats.")
        }
        val legendaryCreature = card.isCreature && card.isLegendary
        val canBe = card.text.contains(DeckValidationConstants.CanBeYourCommanderOracleTextFragment, true)
        if (!legendaryCreature && !canBe) {
            if ((format == DeckFormat.Brawl || format == DeckFormat.StandardBrawl) && card.isPlaneswalker) {
                return ValidationResult.success()
            }
            return ValidationResult.error("'${card.name}' cannot be a commander (must be Legendary Creature).")
        }
        return ValidationResult.success()
    }

    fun validateDeckSize(deck: DeckEntity, currentCards: List<DeckCardEntity>): ValidationResult {
        val format = parseDeckFormat(deck.format)
        val main = currentCards.filter { it.section.equals(DeckCardSections.Main, true) }.sumOf { it.quantity }
        val side = currentCards.filter { it.section.equals(DeckCardSections.Sideboard, true) }.sumOf { it.quantity }
        val commander = currentCards.filter { it.section.equals(DeckCardSections.Commander, true) }.sumOf { it.quantity }
        val issues = mutableListOf<String>()
        if (DeckFormatRules.isCommanderLike(format)) {
            val total = main + commander
            val target = DeckValidationConstants.CommanderLikeDeckTargetCards
            if (total != target) {
                val diff = total - target
                issues += if (diff < 0) "${format.toDisplayName()} deck is ${-diff} card(s) short of $target (currently $total/$target)."
                else "${format.toDisplayName()} deck has $diff extra card(s) over $target (currently $total/$target)."
            }
        } else {
            val minMain = DeckFormatRules.minMainDeckCardsForConstructedWarning(format)
            if (minMain > 0 && main < minMain) issues += "${format.toDisplayName()} deck has only $main main-deck cards (needs at least $minMain)."
            if (DeckFormatRules.usesConstructedSideboardCap(format) && side > DeckValidationConstants.MaxConstructedSideboardCards) {
                issues += "Sideboard has $side cards (maximum is ${DeckValidationConstants.MaxConstructedSideboardCards})."
            }
        }
        return if (issues.isEmpty()) ValidationResult.success() else ValidationResult.warning(issues.joinToString(" "))
    }
}

data class DeckStats(
    val totalCards: Int = 0,
    val lands: Int = 0,
    val creatures: Int = 0,
    val rampCount: Int = 0,
    val cardDrawCount: Int = 0,
    val removalCount: Int = 0,
    val boardWipesCount: Int = 0,
    val avgCmc: Double = 0.0,
    val manaCurve: List<Int> = List(8) { 0 }
)

enum class DeckNextStepKind { ChooseCommander, AddCards, AddLands, RoleGap, TrimMain, TrimSideboard, Ready }
enum class DeckRole { Ramp, CardDraw, Removal, BoardWipes }
data class DeckNextStep(val kind: DeckNextStepKind, val title: String, val role: DeckRole? = null)
data class DeckBuildProgress(val count: Int, val target: Int, val fraction: Double, val isComplete: Boolean, val isOverTarget: Boolean) {
    val displayText get() = "$count / $target"
}

object DeckNextStepAdvisor {
    const val CommanderLikeLandTarget = 37
    const val ConstructedLandTarget = 24
    const val RampTarget = 12
    const val CardDrawTarget = 10
    const val RemovalTarget = 10
    const val BoardWipeTarget = 3
    const val MinCardsForLandAdvice = 10
    const val MinCardsForRoleAdvice = 30
    const val MaxRoleSteps = 2

    fun targetCards(format: DeckFormat) =
        if (format.isCommanderLikeRules()) DeckValidationConstants.CommanderLikeDeckTargetCards
        else DeckValidationConstants.MinMainConstructedDeck

    fun landTarget(format: DeckFormat) =
        if (format.isCommanderLikeRules()) CommanderLikeLandTarget else ConstructedLandTarget

    fun computeProgress(format: DeckFormat, mainCount: Int, commanderCount: Int): DeckBuildProgress {
        val target = targetCards(format)
        val count = if (format.isCommanderLikeRules()) mainCount + commanderCount else mainCount
        val fraction = if (target <= 0) 1.0 else (count.toDouble() / target).coerceIn(0.0, 1.0)
        return DeckBuildProgress(count, target, fraction, count >= target, format.isCommanderLikeRules() && count > target)
    }

    fun getNextSteps(format: DeckFormat, stats: DeckStats, mainCount: Int, commanderCount: Int, sideboardCount: Int): List<DeckNextStep> {
        val steps = mutableListOf<DeckNextStep>()
        val commanderLike = format.isCommanderLikeRules()
        val progress = computeProgress(format, mainCount, commanderCount)
        if (commanderLike && commanderCount == 0) steps += DeckNextStep(DeckNextStepKind.ChooseCommander, "Choose a commander")
        if (progress.count < progress.target) {
            val missing = progress.target - progress.count
            steps += DeckNextStep(DeckNextStepKind.AddCards, if (missing == 1) "Add 1 more card" else "Add $missing more cards")
        }
        val landTarget = landTarget(format)
        if (stats.totalCards >= MinCardsForLandAdvice && stats.lands < landTarget && progress.count < progress.target) {
            steps += DeckNextStep(DeckNextStepKind.AddLands, "Fill lands (${stats.lands}/$landTarget)")
        }
        if (commanderLike && commanderCount > 0 && stats.totalCards >= MinCardsForRoleAdvice) {
            listOf(
                Triple(DeckRole.Ramp, stats.rampCount, RampTarget),
                Triple(DeckRole.CardDraw, stats.cardDrawCount, CardDrawTarget),
                Triple(DeckRole.Removal, stats.removalCount, RemovalTarget),
                Triple(DeckRole.BoardWipes, stats.boardWipesCount, BoardWipeTarget)
            ).filter { it.second < it.third }
                .sortedByDescending { (it.third - it.second).toDouble() / it.third }
                .take(MaxRoleSteps)
                .forEach { (role, have, want) ->
                    steps += DeckNextStep(DeckNextStepKind.RoleGap, "${roleLabel(role)} ($have/$want)", role)
                }
        }
        if (commanderLike && progress.count > progress.target) {
            val extra = progress.count - progress.target
            steps += DeckNextStep(DeckNextStepKind.TrimMain, if (extra == 1) "Cut 1 card" else "Cut $extra cards")
        }
        if (!commanderLike && sideboardCount > DeckValidationConstants.MaxConstructedSideboardCards) {
            steps += DeckNextStep(DeckNextStepKind.TrimSideboard, "Trim sideboard ($sideboardCount/${DeckValidationConstants.MaxConstructedSideboardCards})")
        }
        if (steps.isEmpty()) steps += DeckNextStep(DeckNextStepKind.Ready, "Ready to play!")
        return steps
    }

    fun roleLabel(role: DeckRole) = when (role) {
        DeckRole.Ramp -> "More ramp"
        DeckRole.CardDraw -> "More card draw"
        DeckRole.Removal -> "More removal"
        DeckRole.BoardWipes -> "More board wipes"
    }
}

object DeckCardRoleClassifier {
    fun classify(card: Card): Set<DeckRole> {
        val text = card.text.lowercase()
        val roles = mutableSetOf<DeckRole>()
        if (text.contains("search your library") && (text.contains("land") || text.contains("basic"))) roles += DeckRole.Ramp
        if (text.contains("add {") || text.contains("add one mana")) roles += DeckRole.Ramp
        if (text.contains("draw")) roles += DeckRole.CardDraw
        if (text.contains("destroy target") || text.contains("exile target") || text.contains("deals") && text.contains("damage to")) roles += DeckRole.Removal
        if (text.contains("destroy all") || text.contains("exile all")) roles += DeckRole.BoardWipes
        return roles
    }
}

class DeckBuilderService(
    private val decks: IDeckRepository,
    private val cards: ICardRepository,
    private val validator: DeckValidator
) {
    suspend fun getDecks() = decks.getAllDecks()
    suspend fun getDeck(id: Int) = decks.getDeck(id)
    suspend fun createDeck(name: String, format: String) = decks.createDeck(DeckEntity(name = name, format = format))
    suspend fun deleteDeck(id: Int) = decks.deleteDeck(id)
    suspend fun renameDeck(id: Int, name: String) {
        val deck = decks.getDeck(id) ?: return
        deck.name = name
        decks.updateDeck(deck)
    }

    suspend fun addCard(deckId: Int, cardUuid: String, section: String, quantity: Int = 1): ValidationResult {
        val deck = decks.getDeck(deckId) ?: return ValidationResult.error("Deck not found.")
        val card = cards.getCardDetails(cardUuid)
        val current = decks.getDeckCards(deckId)
        val result = validator.validateCardAddition(deck, card, quantity, current, targetSection = section)
        if (!result.isSuccess) return result
        val existing = current.firstOrNull { it.cardId == cardUuid && it.section.equals(section, true) }
        if (existing == null) decks.addCardToDeck(DeckCardEntity(deckId, cardUuid, quantity, section))
        else decks.updateCardQuantity(deckId, cardUuid, section, existing.quantity + quantity)
        if (section.equals(DeckCardSections.Commander, true)) {
            deck.commanderId = cardUuid
            deck.commanderName = card.name
            deck.colorIdentity = card.getColorIdentity().asString()
            decks.updateDeck(deck)
        }
        return ValidationResult.success()
    }

    suspend fun changeQuantity(deckId: Int, cardId: String, section: String, quantity: Int) {
        decks.updateCardQuantity(deckId, cardId, section, quantity)
    }

    suspend fun stats(deckId: Int): DeckStats {
        val rows = decks.getDeckCards(deckId)
        val loaded = cards.getCards(rows.map { it.cardId }.distinct())
        var lands = 0
        var creatures = 0
        var ramp = 0
        var draw = 0
        var removal = 0
        var wipes = 0
        var total = 0
        var cmcSum = 0.0
        var nonLand = 0
        val curve = MutableList(8) { 0 }
        rows.forEach { row ->
            val card = loaded[row.cardId] ?: return@forEach
            total += row.quantity
            if (card.isLand) lands += row.quantity
            if (card.isCreature) creatures += row.quantity
            val roles = DeckCardRoleClassifier.classify(card)
            if (DeckRole.Ramp in roles) ramp += row.quantity
            if (DeckRole.CardDraw in roles) draw += row.quantity
            if (DeckRole.Removal in roles) removal += row.quantity
            if (DeckRole.BoardWipes in roles) wipes += row.quantity
            if (!card.isLand) {
                nonLand += row.quantity
                cmcSum += card.effectiveManaValue * row.quantity
                val bucket = card.effectiveManaValue.toInt().coerceIn(0, 7)
                curve[bucket] += row.quantity
            }
        }
        return DeckStats(total, lands, creatures, ramp, draw, removal, wipes, if (nonLand > 0) cmcSum / nonLand else 0.0, curve)
    }
}
