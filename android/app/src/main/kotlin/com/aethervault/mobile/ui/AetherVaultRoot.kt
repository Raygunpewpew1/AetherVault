package com.aethervault.mobile.ui

import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Collections
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material.icons.filled.StackedBarChart
import androidx.compose.material.icons.filled.Style
import androidx.compose.material3.Icon
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.hilt.navigation.compose.hiltViewModel
import androidx.navigation.NavType
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.currentBackStackEntryAsState
import androidx.navigation.compose.rememberNavController
import androidx.navigation.navArgument
import com.aethervault.coreui.Background
import com.aethervault.coreui.Surface

@Composable
fun AetherVaultRoot(vm: AppViewModel = hiltViewModel()) {
    val loading by vm.loading.collectAsState()
    LaunchedEffect(Unit) { vm.start() }
    if (!loading.ready) {
        LoadingScreen(loading, onRetry = { vm.start() })
        return
    }
    val nav = rememberNavController()
    val back by nav.currentBackStackEntryAsState()
    val route = back?.destination?.route ?: "search"
    val tabs = listOf(
        Triple("search", "Search", Icons.Filled.Search),
        Triple("collection", "Collection", Icons.Filled.Collections),
        Triple("stats", "Stats", Icons.Filled.StackedBarChart),
        Triple("decks", "Decks", Icons.Filled.Style),
        Triple("settings", "Settings", Icons.Filled.Settings)
    )
    val showBar = tabs.any { it.first == route }
    Scaffold(
        containerColor = Background,
        bottomBar = {
            if (showBar) {
                NavigationBar(containerColor = Surface) {
                    tabs.forEach { (id, label, icon) ->
                        NavigationBarItem(
                            selected = route == id,
                            onClick = { nav.navigate(id) { launchSingleTop = true } },
                            icon = { Icon(icon, contentDescription = label) },
                            label = { Text(label) }
                        )
                    }
                }
            }
        }
    ) { padding ->
        NavHost(nav, startDestination = "search", modifier = Modifier.padding(padding)) {
            composable("search") { SearchScreen(vm, onOpen = { nav.navigate("card/$it") }, onFilters = { nav.navigate("filters") }) }
            composable("collection") { CollectionScreen(vm, onOpen = { nav.navigate("card/$it") }) }
            composable("stats") { StatsScreen(vm) }
            composable("decks") { DecksScreen(vm, onOpen = { nav.navigate("deck/$it") }, onCreate = { nav.navigate("createDeck") }, onPaste = { nav.navigate("pasteDeck") }) }
            composable("settings") { SettingsScreen(vm) }
            composable("filters") { FiltersScreen(vm, onDone = { nav.popBackStack() }) }
            composable("createDeck") { CreateDeckScreen(vm, onCreated = { nav.navigate("deck/$it") { popUpTo("decks") } }, onCancel = { nav.popBackStack() }) }
            composable("pasteDeck") { PasteDeckScreen(vm, onImported = { nav.navigate("deck/$it") { popUpTo("decks") } }, onCancel = { nav.popBackStack() }) }
            composable("card/{uuid}", arguments = listOf(navArgument("uuid") { type = NavType.StringType })) {
                CardDetailScreen(it.arguments?.getString("uuid").orEmpty(), onBack = { nav.popBackStack() }, onAddDeck = { uuid -> nav.navigate("addToDeck/$uuid") })
            }
            composable("deck/{id}", arguments = listOf(navArgument("id") { type = NavType.IntType })) {
                DeckDetailScreen(it.arguments?.getInt("id") ?: 0, onBack = { nav.popBackStack() }, onOpenCard = { uuid -> nav.navigate("card/$uuid") })
            }
            composable("addToDeck/{uuid}", arguments = listOf(navArgument("uuid") { type = NavType.StringType })) {
                AddToDeckScreen(vm, it.arguments?.getString("uuid").orEmpty(), onDone = { nav.popBackStack() })
            }
        }
    }
}
