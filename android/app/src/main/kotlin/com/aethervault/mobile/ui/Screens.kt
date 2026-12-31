package com.aethervault.mobile.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.FilterChip
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.hilt.navigation.compose.hiltViewModel
import coil.compose.AsyncImage
import com.aethervault.catalog.core.DeckFormat
import com.aethervault.catalog.core.ScryfallCdn
import com.aethervault.catalog.core.ScryfallSize
import com.aethervault.catalog.core.SearchOptions
import com.aethervault.catalog.core.toDbField
import com.aethervault.catalog.core.toDisplayName
import com.aethervault.coreui.Background
import com.aethervault.coreui.CardGrid
import com.aethervault.coreui.CardRulesText
import com.aethervault.coreui.ManaCostRow
import com.aethervault.coreui.Primary
import com.aethervault.coreui.Surface
import com.aethervault.coreui.TextPrimary
import com.aethervault.coreui.TextSecondary
import com.aethervault.coreui.ViewMode
import com.aethervault.domain.DeckCardSections
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

@Composable
fun LoadingScreen(state: LoadingUi, onRetry: () -> Unit) {
    Column(
        Modifier.fillMaxSize().background(Background).padding(24.dp),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        Text("AetherVault", color = Primary, fontSize = 28.sp)
        Spacer(Modifier.height(16.dp))
        Text(state.error ?: state.message, color = TextPrimary)
        Spacer(Modifier.height(12.dp))
        LinearProgressIndicator(progress = { state.percent / 100f }, modifier = Modifier.fillMaxWidth())
        if (state.error != null) {
            Spacer(Modifier.height(16.dp))
            Button(onClick = onRetry) { Text("Retry") }
        }
    }
}

@Composable
fun SearchScreen(vm: AppViewModel, onOpen: (String) -> Unit, onFilters: () -> Unit) {
    val query by vm.searchQuery.collectAsState()
    val cards by vm.searchCards.collectAsState()
    val total by vm.searchTotal.collectAsState()
    val mode by vm.viewMode.collectAsState()
    Column(Modifier.fillMaxSize().background(Background)) {
        Row(Modifier.fillMaxWidth().padding(8.dp), verticalAlignment = Alignment.CenterVertically) {
            OutlinedTextField(query, vm::onSearchQuery, modifier = Modifier.weight(1f), placeholder = { Text("Search cards") }, singleLine = true)
            TextButton(onClick = onFilters) { Text("Filters") }
        }
        Row(Modifier.padding(horizontal = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            FilterChip(mode == ViewMode.Grid, { vm.viewMode.value = ViewMode.Grid }, { Text("Grid") })
            FilterChip(mode == ViewMode.List, { vm.viewMode.value = ViewMode.List }, { Text("List") })
            FilterChip(mode == ViewMode.TextOnly, { vm.viewMode.value = ViewMode.TextOnly }, { Text("Text") })
            Text("$total cards", color = TextSecondary, modifier = Modifier.padding(8.dp))
        }
        CardGrid(cards, mode, Modifier.weight(1f), onCardClick = { onOpen(it.id.value) }, onVisibleRange = { _, end ->
            if (end >= cards.lastIndex - 6) vm.loadMoreSearch()
        })
    }
}

@Composable
fun FiltersScreen(vm: AppViewModel, onDone: () -> Unit) {
    val current by vm.searchOptions.collectAsState()
    var type by remember { mutableStateOf(current.typeFilter) }
    var colors by remember { mutableStateOf(current.colorFilter) }
    var set by remember { mutableStateOf(current.setFilter) }
    var text by remember { mutableStateOf(current.textFilter) }
    var legal by remember { mutableStateOf(current.useLegalFormat) }
    var format by remember { mutableStateOf(current.legalFormat) }
    Column(Modifier.fillMaxSize().background(Background).padding(16.dp).verticalScroll(rememberScrollState())) {
        Text("Search filters", color = TextPrimary, fontSize = 22.sp)
        OutlinedTextField(type, { type = it }, label = { Text("Type") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(colors, { colors = it }, label = { Text("Colors (W,U,B,R,G,C)") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(set, { set = it }, label = { Text("Set code") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(text, { text = it }, label = { Text("Rules text") }, modifier = Modifier.fillMaxWidth())
        Row(verticalAlignment = Alignment.CenterVertically) {
            FilterChip(legal, { legal = !legal }, { Text("Legal in ${format.toDisplayName()}") })
        }
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            listOf(DeckFormat.Standard, DeckFormat.Modern, DeckFormat.Commander, DeckFormat.Pioneer).forEach {
                FilterChip(format == it, { format = it }, { Text(it.toDisplayName()) })
            }
        }
        Spacer(Modifier.height(16.dp))
        Button(onClick = {
            vm.applyFilters(
                current.clone().also {
                    it.typeFilter = type
                    it.colorFilter = colors
                    it.setFilter = set
                    it.textFilter = text
                    it.useLegalFormat = legal
                    it.legalFormat = format
                }
            )
            onDone()
        }) { Text("Apply") }
        TextButton(onClick = {
            vm.applyFilters(SearchOptions.default())
            onDone()
        }) { Text("Clear") }
    }
}

@Composable
fun CollectionScreen(vm: AppViewModel, onOpen: (String) -> Unit) {
    val cards by vm.collectionCards.collectAsState()
    val mode by vm.viewMode.collectAsState()
    Column(Modifier.fillMaxSize().background(Background)) {
        Text("Collection", color = TextPrimary, fontSize = 22.sp, modifier = Modifier.padding(12.dp))
        CardGrid(cards, mode, Modifier.weight(1f), dragEnabled = true, onCardClick = { onOpen(it.id.value) }, onReorder = { from, to ->
            val items = vm.collectionItems.value.toMutableList()
            if (from in items.indices && to in items.indices) {
                val moved = items.removeAt(from)
                items.add(to, moved)
                vm.collectionItems.value = items
            }
        })
    }
}

@Composable
fun StatsScreen(vm: AppViewModel) {
    val stats by vm.stats.collectAsState()
    Column(Modifier.fillMaxSize().background(Background).padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text("Stats", color = TextPrimary, fontSize = 22.sp)
        StatRow("Total cards", stats.totalCards.toString())
        StatRow("Unique", stats.uniqueCards.toString())
        StatRow("Creatures", stats.creatureCount.toString())
        StatRow("Spells", stats.spellCount.toString())
        StatRow("Lands", stats.landCount.toString())
        StatRow("Common / Uncommon / Rare / Mythic", "${stats.commonCount} / ${stats.uncommonCount} / ${stats.rareCount} / ${stats.mythicCount}")
        StatRow("Foils", stats.foilCount.toString())
        StatRow("Avg CMC (non-lands)", String.format("%.2f", stats.avgCmc))
        DonutLegend(stats.creatureCount, stats.spellCount, stats.landCount)
    }
}

@Composable
private fun StatRow(label: String, value: String) {
    Row(Modifier.fillMaxWidth().background(Surface).padding(12.dp), horizontalArrangement = Arrangement.SpaceBetween) {
        Text(label, color = TextSecondary)
        Text(value, color = TextPrimary)
    }
}

@Composable
private fun DonutLegend(creatures: Int, spells: Int, lands: Int) {
    val total = (creatures + spells + lands).coerceAtLeast(1)
    Column(Modifier.fillMaxWidth().background(Surface).padding(12.dp)) {
        Text("Type mix", color = TextPrimary)
        Text("Creatures ${(creatures * 100 / total)}% · Spells ${(spells * 100 / total)}% · Lands ${(lands * 100 / total)}%", color = TextSecondary)
    }
}

@Composable
fun DecksScreen(vm: AppViewModel, onOpen: (Int) -> Unit, onCreate: () -> Unit, onPaste: () -> Unit) {
    val decks by vm.decks.collectAsState()
    Column(Modifier.fillMaxSize().background(Background)) {
        Row(Modifier.fillMaxWidth().padding(12.dp), horizontalArrangement = Arrangement.SpaceBetween) {
            Text("Decks", color = TextPrimary, fontSize = 22.sp)
            Row {
                TextButton(onClick = onPaste) { Text("Paste") }
                TextButton(onClick = onCreate) { Text("New") }
            }
        }
        LazyColumn {
            items(decks, key = { it.id }) { deck ->
                Column(Modifier.fillMaxWidth().clickable { onOpen(deck.id) }.padding(16.dp)) {
                    Text(deck.name, color = TextPrimary, fontSize = 18.sp)
                    Text("${deck.formatDisplay} · ${deck.cardCount} cards ${deck.commanderDisplay()}", color = TextSecondary)
                }
            }
        }
    }
}

private fun com.aethervault.domain.DeckEntity.commanderDisplay() = if (hasCommander) "· $commanderName" else ""

@Composable
fun CreateDeckScreen(vm: AppViewModel, onCreated: (Int) -> Unit, onCancel: () -> Unit) {
    var name by remember { mutableStateOf("") }
    var format by remember { mutableStateOf(DeckFormat.Commander) }
    Column(Modifier.fillMaxSize().background(Background).padding(16.dp)) {
        Text("Create deck", color = TextPrimary, fontSize = 22.sp)
        OutlinedTextField(name, { name = it }, label = { Text("Name") }, modifier = Modifier.fillMaxWidth())
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            DeckFormat.entries.take(8).forEach {
                FilterChip(format == it, { format = it }, { Text(it.toDisplayName()) })
            }
        }
        Button(onClick = {
            // create is suspend; handled below
        }, enabled = false) { Text("Create") }
        CreateDeckButton(vm, name, format, onCreated)
        TextButton(onClick = onCancel) { Text("Cancel") }
    }
}

@Composable
private fun CreateDeckButton(vm: AppViewModel, name: String, format: DeckFormat, onCreated: (Int) -> Unit) {
    var pending by remember { mutableStateOf(false) }
    LaunchedEffect(pending) {
        if (pending) {
            val id = vm.createDeck(name.ifBlank { "New deck" }, format.toDbField())
            onCreated(id)
        }
    }
    Button(onClick = { pending = true }, enabled = !pending) { Text("Create") }
}

@Composable
fun PasteDeckScreen(vm: AppViewModel, onImported: (Int) -> Unit, onCancel: () -> Unit) {
    var name by remember { mutableStateOf("Imported deck") }
    var text by remember { mutableStateOf("") }
    var pending by remember { mutableStateOf(false) }
    LaunchedEffect(pending) {
        if (pending) {
            val (id, _) = vm.importDeck(name, "commander", text)
            onImported(id)
        }
    }
    Column(Modifier.fillMaxSize().background(Background).padding(16.dp)) {
        Text("Paste decklist", color = TextPrimary, fontSize = 22.sp)
        OutlinedTextField(name, { name = it }, label = { Text("Deck name") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(text, { text = it }, label = { Text("Deck list") }, modifier = Modifier.fillMaxWidth().height(240.dp))
        Button(onClick = { pending = true }, enabled = text.isNotBlank() && !pending) { Text("Import") }
        TextButton(onClick = onCancel) { Text("Cancel") }
    }
}

@Composable
fun SettingsScreen(vm: AppViewModel) {
    val loading by vm.loading.collectAsState()
    Column(Modifier.fillMaxSize().background(Background).padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Text("Settings", color = TextPrimary, fontSize = 22.sp)
        Text("Compose port running beside the MAUI app.", color = TextSecondary)
        Text("Catalog: ${if (loading.ready) "ready" else loading.message}", color = TextPrimary)
        Button(onClick = { vm.start() }) { Text("Re-check database") }
        Text("Collection DB stays in app storage as MyCollection.sqlite.", color = TextSecondary)
    }
}

@Composable
fun CardDetailScreen(uuid: String, onBack: () -> Unit, onAddDeck: (String) -> Unit, vm: CardDetailViewModel = hiltViewModel()) {
    val card by vm.card.collectAsState()
    val qty by vm.quantity.collectAsState()
    LaunchedEffect(uuid) { vm.load(uuid) }
    val c = card
    Column(Modifier.fillMaxSize().background(Background).verticalScroll(rememberScrollState()).padding(16.dp)) {
        TextButton(onClick = onBack) { Text("Back") }
        if (c == null) {
            Text("Loading…", color = TextSecondary)
            return
        }
        AsyncImage(
            model = ScryfallCdn.getImageUrl(c.imageId, ScryfallSize.Normal),
            contentDescription = c.name,
            contentScale = ContentScale.FillWidth,
            modifier = Modifier.fillMaxWidth()
        )
        Text(c.name, color = TextPrimary, fontSize = 24.sp)
        ManaCostRow(c.manaCost)
        Text(c.cardType, color = TextSecondary)
        CardRulesText(c.text, Modifier.padding(vertical = 8.dp))
        if (c.power.isNotEmpty()) Text("${c.power}/${c.toughness}", color = TextPrimary)
        Text("${c.setName} · ${c.setCode} #${c.number}", color = TextSecondary)
        Text("Owned: $qty", color = TextPrimary)
        Row {
            Button(onClick = { vm.add(c.uuid) }) { Text("Add to collection") }
            TextButton(onClick = { onAddDeck(c.uuid) }) { Text("Add to deck") }
        }
        c.rulings.forEach { Text("${it.date}: ${it.text}", color = TextSecondary, fontSize = 13.sp) }
    }
}

@Composable
fun DeckDetailScreen(deckId: Int, onBack: () -> Unit, onOpenCard: (String) -> Unit, vm: DeckDetailViewModel = hiltViewModel()) {
    val deck by vm.deck.collectAsState()
    val cards by vm.cards.collectAsState()
    val steps by vm.steps.collectAsState()
    val stats by vm.stats.collectAsState()
    val validation by vm.validation.collectAsState()
    val query by vm.addQuery.collectAsState()
    val results by vm.addResults.collectAsState()
    var tab by remember { mutableStateOf(0) }
    LaunchedEffect(deckId) { vm.load(deckId) }
    Column(Modifier.fillMaxSize().background(Background).padding(12.dp)) {
        TextButton(onClick = onBack) { Text("Back") }
        Text(deck?.name ?: "Deck", color = TextPrimary, fontSize = 22.sp)
        Text(deck?.formatDisplay.orEmpty(), color = TextSecondary)
        validation?.message?.takeIf { it.isNotBlank() }?.let { Text(it, color = Primary) }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            FilterChip(tab == 0, { tab = 0 }, { Text("Cards") })
            FilterChip(tab == 1, { tab = 1 }, { Text("Insights") })
            FilterChip(tab == 2, { tab = 2 }, { Text("Add") })
        }
        when (tab) {
            0 -> LazyColumn {
                items(cards, key = { it.first.cardId + it.first.section }) { (row, card) ->
                    Row(Modifier.fillMaxWidth().clickable { onOpenCard(card.uuid) }.padding(8.dp), horizontalArrangement = Arrangement.SpaceBetween) {
                        Column(Modifier.weight(1f)) {
                            Text("${row.quantity} ${card.name}", color = TextPrimary)
                            Text(row.section, color = TextSecondary, fontSize = 12.sp)
                        }
                        Row {
                            TextButton(onClick = { vm.changeQty(deckId, row.cardId, row.section, row.quantity - 1) }) { Text("-") }
                            TextButton(onClick = { vm.changeQty(deckId, row.cardId, row.section, row.quantity + 1) }) { Text("+") }
                        }
                    }
                }
            }
            1 -> Column(Modifier.verticalScroll(rememberScrollState())) {
                Text("Lands ${stats.lands} · Avg CMC ${"%.2f".format(stats.avgCmc)}", color = TextPrimary)
                steps.forEach { Text(it.title, color = Primary, modifier = Modifier.padding(vertical = 4.dp)) }
                Text("Curve: ${stats.manaCurve.joinToString()}", color = TextSecondary)
            }
            else -> Column {
                OutlinedTextField(query, { vm.searchAdd(it) }, modifier = Modifier.fillMaxWidth(), placeholder = { Text("Add cards") })
                LazyColumn {
                    items(results, key = { it.uuid }) { card ->
                        Row(Modifier.fillMaxWidth().padding(8.dp), horizontalArrangement = Arrangement.SpaceBetween) {
                            Text(card.name, color = TextPrimary, modifier = Modifier.weight(1f).clickable { onOpenCard(card.uuid) })
                            TextButton(onClick = { vm.addCard(deckId, card.uuid, DeckCardSections.Main) }) { Text("Add") }
                            TextButton(onClick = { vm.addCard(deckId, card.uuid, DeckCardSections.Commander) }) { Text("Cmd") }
                        }
                    }
                }
            }
        }
    }
}

@Composable
fun AddToDeckScreen(vm: AppViewModel, uuid: String, onDone: () -> Unit) {
    val decks by vm.decks.collectAsState()
    var message by remember { mutableStateOf("") }
    Column(Modifier.fillMaxSize().background(Background).padding(16.dp)) {
        Text("Add to deck", color = TextPrimary, fontSize = 22.sp)
        decks.forEach { deck ->
            Text(deck.name, color = TextPrimary, modifier = Modifier.fillMaxWidth().clickable {
                // fire-and-forget via viewModelScope is not available here; use graph through a small helper
            }.padding(12.dp))
        }
        AddToDeckList(vm, uuid, decks, onDone) { message = it }
        if (message.isNotEmpty()) Text(message, color = Primary)
        TextButton(onClick = onDone) { Text("Close") }
    }
}

@Composable
private fun AddToDeckList(
    vm: AppViewModel,
    uuid: String,
    decks: List<com.aethervault.domain.DeckEntity>,
    onDone: () -> Unit,
    onMessage: (String) -> Unit
) {
    var target by remember { mutableStateOf<Int?>(null) }
    LaunchedEffect(target) {
        val id = target ?: return@LaunchedEffect
        val result = withContext(Dispatchers.IO) { vm.graph.deckBuilder.addCard(id, uuid, DeckCardSections.Main) }
        onMessage(if (result.isSuccess) "Added" else result.message)
        if (result.isSuccess) onDone()
    }
    decks.forEach { deck ->
        Text(deck.name, color = Primary, modifier = Modifier.fillMaxWidth().clickable { target = deck.id }.padding(12.dp))
    }
}
