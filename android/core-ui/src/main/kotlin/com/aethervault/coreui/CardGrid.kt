package com.aethervault.coreui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectDragGesturesAfterLongPress
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import coil.request.ImageRequest
import com.aethervault.catalog.core.ScryfallCdn
import com.aethervault.catalog.core.ScryfallSize
import kotlin.math.roundToInt

@Composable
fun CardGrid(
    cards: List<CardState>,
    viewMode: ViewMode,
    modifier: Modifier = Modifier,
    dragEnabled: Boolean = false,
    onCardClick: (CardState) -> Unit,
    onVisibleRange: (Int, Int) -> Unit = { _, _ -> },
    onReorder: (from: Int, to: Int) -> Unit = { _, _ -> }
) {
    val scroll = rememberScrollState()
    val density = LocalDensity.current
    val context = LocalContext.current
    BoxWithConstraints(modifier.fillMaxSize()) {
        val widthDp = constraints.maxWidth / density.density
        val heightDp = constraints.maxHeight / density.density
        val scrollDp = scroll.value / density.density
        val largeScreen = widthDp >= 600f
        val config = GridConfig(
            minCardWidth = if (largeScreen) 160f else 120f,
            cardSpacing = 8f,
            labelHeight = if (largeScreen) 52f else 42f,
            viewMode = viewMode
        )
        val render = remember(cards, config, widthDp, heightDp, scrollDp) {
            GridLayoutEngine.calculate(
                GridState(cards, config, Viewport(widthDp, heightDp, scrollDp))
            )
        }
        LaunchedEffect(render.visibleStart, render.visibleEnd) {
            if (render.visibleEnd >= render.visibleStart) onVisibleRange(render.visibleStart, render.visibleEnd)
        }
        var dragFrom by remember { mutableIntStateOf(-1) }
        Box(
            Modifier
                .fillMaxSize()
                .verticalScroll(scroll)
        ) {
            Box(Modifier.fillMaxWidth().height(render.totalHeight.dp)) {
                render.commands.forEach { cmd ->
                    val imageUrl = ScryfallCdn.getImageUrl(cmd.card.imageId, ScryfallSize.Small)
                    Box(
                        Modifier
                            .offset {
                                IntOffset(
                                    (cmd.left * density.density).roundToInt(),
                                    (cmd.top * density.density).roundToInt()
                                )
                            }
                            .width((cmd.right - cmd.left).dp)
                            .height((cmd.bottom - cmd.top).dp)
                            .background(CardBackground)
                            .clickable { onCardClick(cmd.card) }
                            .then(
                                if (dragEnabled) Modifier.pointerInput(cmd.index) {
                                    detectDragGesturesAfterLongPress(
                                        onDragStart = { dragFrom = cmd.index },
                                        onDragEnd = { dragFrom = -1 },
                                        onDragCancel = { dragFrom = -1 },
                                        onDrag = { change, _ ->
                                            change.consume()
                                            val target = render.commands.minByOrNull {
                                                val cx = (it.left + it.right) / 2
                                                val cy = (it.top + it.bottom) / 2 - scroll.value
                                                val dx = cx - change.position.x
                                                val dy = cy - change.position.y
                                                dx * dx + dy * dy
                                            }?.index
                                            if (dragFrom >= 0 && target != null && target != dragFrom) {
                                                onReorder(dragFrom, target)
                                                dragFrom = target
                                            }
                                        }
                                    )
                                } else Modifier
                            )
                    ) {
                        if (viewMode == ViewMode.TextOnly) {
                            Text(cmd.card.name, color = TextPrimary, maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.padding(8.dp))
                        } else {
                            Column(Modifier.fillMaxSize()) {
                                AsyncImage(
                                    model = ImageRequest.Builder(context)
                                        .data(imageUrl)
                                        .crossfade(true)
                                        .build(),
                                    contentDescription = cmd.card.name,
                                    contentScale = ContentScale.Crop,
                                    modifier = Modifier.fillMaxWidth().weight(1f, fill = true)
                                )
                                Text(
                                    cmd.card.name,
                                    color = TextPrimary,
                                    fontSize = 11.sp,
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis,
                                    modifier = Modifier.padding(horizontal = 4.dp, vertical = 2.dp)
                                )
                                if (cmd.card.displayPrice.isNotEmpty()) {
                                    Text(cmd.card.displayPrice, color = Primary, fontSize = 10.sp, modifier = Modifier.padding(horizontal = 4.dp))
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
