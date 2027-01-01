package com.aethervault.mobile.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.aethervault.catalog.core.Card
import com.aethervault.catalog.core.SearchOptions
import com.aethervault.coreui.CardId
import com.aethervault.coreui.CardState
import com.aethervault.coreui.ViewMode
import com.aethervault.domain.CollectionItem
import com.aethervault.domain.CollectionStats
import com.aethervault.domain.DeckCardEntity
import com.aethervault.domain.DeckEntity
import com.aethervault.domain.DeckNextStep
import com.aethervault.domain.DeckNextStepAdvisor
import com.aethervault.domain.DeckStats
import com.aethervault.domain.DomainGraph
import com.aethervault.domain.ValidationResult
import com.aethervault.catalog.core.parseDeckFormat
import dagger.hilt.android.lifecycle.HiltViewModel
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import javax.inject.Inject

data class LoadingUi(val message: String = "Starting…", val percent: Int = 0, val error: String? = null, val ready: Boolean = false)

@HiltViewModel
class AppViewModel @Inject constructor(
    val graph: DomainGraph
) : ViewModel() {
    val loading = MutableStateFlow(LoadingUi())
    val searchQuery = MutableStateFlow("")
    val searchOptions = MutableStateFlow(SearchOptions.default())
    val searchCards = MutableStateFlow<List<CardState>>(emptyList())
    val searchTotal = MutableStateFlow(0)
    val searchBusy = MutableStateFlow(false)
    val viewMode = MutableStateFlow(ViewMode.Grid)
    val collectionItems = MutableStateFlow<List<CollectionItem>>(emptyList())
    val collectionCards = MutableStateFlow<List<CardState>>(emptyList())
    val stats = MutableStateFlow(CollectionStats())
    val decks = MutableStateFlow<List<DeckEntity>>(emptyList())
    val status = MutableStateFlow("")
    private var searchJob: Job? = null
    private var searchOffset = 0

    fun start() {
        viewModelScope.launch {
            loading.value = LoadingUi("Starting…", 1)
            val ok = try {
                withContext(Dispatchers.IO) {
                    graph.catalog.initialize { msg, pct -> loading.value = LoadingUi(msg, pct) }
                }
            } catch (t: Throwable) {
                loading.value = LoadingUi(error = t.message ?: "Could not open the card database.", ready = false)
                return@launch
            }
            if (!ok) {
                loading.value = LoadingUi(error = loading.value.message.ifBlank { "Could not open the card database." }, ready = false)
                return@launch
            }
            try {
                withContext(Dispatchers.IO) { graph.prices.ensurePrices { msg, pct -> loading.value = LoadingUi(msg, pct) } }
                loading.value = LoadingUi("Ready", 100, ready = true)
                refreshCollection()
                refreshDecks()
                runSearch(reset = true)
            } catch (t: Throwable) {
                loading.value = LoadingUi(error = t.message ?: "Could not finish startup.", ready = false)
            }
        }
    }

    fun onSearchQuery(value: String) {
        searchQuery.value = value
        searchJob?.cancel()
        searchJob = viewModelScope.launch {
            delay(750)
            runSearch(reset = true)
        }
    }

    fun applyFilters(options: SearchOptions) {
        searchOptions.value = options
        runSearch(reset = true)
    }

    fun loadMoreSearch() {
        if (searchBusy.value) return
        if (searchCards.value.size >= searchTotal.value) return
        runSearch(reset = false)
    }

    fun runSearch(reset: Boolean) {
        searchJob = viewModelScope.launch {
            searchBusy.value = true
            try {
                if (reset) searchOffset = 0
                val options = searchOptions.value.clone().also { it.nameFilter = searchQuery.value }
                val page = withContext(Dispatchers.IO) { graph.search.search(options, 50, searchOffset) }
                val prices = withContext(Dispatchers.IO) { graph.prices.getPricesBulk(page.cards.map { it.uuid }) }
                val mapped = page.cards.map { card ->
                    CardState(
                        id = CardId(card.uuid),
                        name = card.name,
                        setCode = card.setCode,
                        number = card.number,
                        scryfallId = card.scryfallId,
                        manaCost = card.manaCost,
                        typeLine = card.cardType,
                        displayPrice = graph.prices.displayPrice(prices[card.uuid]),
                        imageId = card.imageId
                    )
                }
                searchCards.value = if (reset) mapped else searchCards.value + mapped
                searchTotal.value = page.totalCount
                searchOffset = searchCards.value.size
            } catch (t: Throwable) {
                status.value = t.message ?: "Search failed"
            } finally {
                searchBusy.value = false
            }
        }
    }

    fun refreshCollection() {
        viewModelScope.launch {
            try {
                val items = withContext(Dispatchers.IO) { graph.collection.getCollection() }
                collectionItems.value = items
                val prices = withContext(Dispatchers.IO) { graph.prices.getPricesBulk(items.map { it.cardUuid }) }
                collectionCards.value = items.map { item ->
                    CardState(
                        CardId(item.card.uuid), item.card.name, item.card.setCode, item.card.number, item.card.scryfallId,
                        quantity = item.quantity, manaCost = item.card.manaCost, typeLine = item.card.cardType,
                        displayPrice = graph.prices.displayPrice(prices[item.cardUuid]), imageId = item.card.imageId
                    )
                }
                stats.value = withContext(Dispatchers.IO) { graph.collection.getStats() }
            } catch (t: Throwable) {
                status.value = t.message ?: "Could not load collection"
            }
        }
    }

    fun addToCollection(uuid: String) {
        viewModelScope.launch {
            withContext(Dispatchers.IO) { graph.collection.addCard(uuid) }
            refreshCollection()
            status.value = "Added to collection"
        }
    }

    fun refreshDecks() {
        viewModelScope.launch {
            try {
                decks.value = withContext(Dispatchers.IO) { graph.deckBuilder.getDecks() }
            } catch (t: Throwable) {
                status.value = t.message ?: "Could not load decks"
            }
        }
    }

    suspend fun loadCard(uuid: String): Card = withContext(Dispatchers.IO) { graph.cards.getCardWithRulings(uuid) }

    suspend fun createDeck(name: String, format: String): Int {
        val id = withContext(Dispatchers.IO) { graph.deckBuilder.createDeck(name, format) }
        refreshDecks()
        return id
    }

    suspend fun importDeck(name: String, format: String, text: String): Pair<Int, List<String>> {
        val result = withContext(Dispatchers.IO) { graph.deckImporter.importIntoNewDeck(name, format, text) }
        refreshDecks()
        return result
    }
}

@HiltViewModel
class CardDetailViewModel @Inject constructor(private val graph: DomainGraph) : ViewModel() {
    val card = MutableStateFlow<Card?>(null)
    val quantity = MutableStateFlow(0)
    fun load(uuid: String) {
        viewModelScope.launch {
            card.value = withContext(Dispatchers.IO) { graph.cards.getCardWithRulings(uuid) }
            quantity.value = withContext(Dispatchers.IO) { graph.collectionRepo.getQuantity(uuid) }
        }
    }
    fun add(uuid: String) {
        viewModelScope.launch {
            withContext(Dispatchers.IO) { graph.collection.addCard(uuid) }
            quantity.value = withContext(Dispatchers.IO) { graph.collectionRepo.getQuantity(uuid) }
        }
    }
}

@HiltViewModel
class DeckDetailViewModel @Inject constructor(private val graph: DomainGraph) : ViewModel() {
    val deck = MutableStateFlow<DeckEntity?>(null)
    val cards = MutableStateFlow<List<Pair<DeckCardEntity, Card>>>(emptyList())
    val stats = MutableStateFlow(DeckStats())
    val steps = MutableStateFlow<List<DeckNextStep>>(emptyList())
    val validation = MutableStateFlow<ValidationResult?>(null)
    val addQuery = MutableStateFlow("")
    val addResults = MutableStateFlow<List<Card>>(emptyList())

    fun load(deckId: Int) {
        viewModelScope.launch {
            val d = withContext(Dispatchers.IO) { graph.deckRepo.getDeck(deckId) } ?: return@launch
            deck.value = d
            val rows = withContext(Dispatchers.IO) { graph.deckRepo.getDeckCards(deckId) }
            val loaded = withContext(Dispatchers.IO) { graph.cards.getCards(rows.map { it.cardId }) }
            cards.value = rows.map { it to (loaded[it.cardId] ?: Card(uuid = it.cardId, name = it.cardId)) }
            val st = withContext(Dispatchers.IO) { graph.deckBuilder.stats(deckId) }
            stats.value = st
            val format = parseDeckFormat(d.format)
            val main = rows.filter { it.section.equals("Main", true) }.sumOf { it.quantity }
            val cmd = rows.filter { it.section.equals("Commander", true) }.sumOf { it.quantity }
            val side = rows.filter { it.section.equals("Sideboard", true) }.sumOf { it.quantity }
            steps.value = DeckNextStepAdvisor.getNextSteps(format, st, main, cmd, side)
            validation.value = graph.validator.validateDeckSize(d, rows)
        }
    }

    fun changeQty(deckId: Int, cardId: String, section: String, qty: Int) {
        viewModelScope.launch {
            withContext(Dispatchers.IO) { graph.deckBuilder.changeQuantity(deckId, cardId, section, qty) }
            load(deckId)
        }
    }

    fun searchAdd(query: String) {
        addQuery.value = query
        viewModelScope.launch {
            delay(400)
            val options = SearchOptions(nameFilter = query)
            addResults.value = withContext(Dispatchers.IO) { graph.search.search(options, 30, 0).cards }
        }
    }

    fun addCard(deckId: Int, uuid: String, section: String) {
        viewModelScope.launch {
            val result = withContext(Dispatchers.IO) { graph.deckBuilder.addCard(deckId, uuid, section) }
            validation.value = result
            load(deckId)
        }
    }
}
