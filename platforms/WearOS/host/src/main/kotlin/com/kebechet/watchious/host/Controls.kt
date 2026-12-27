package com.kebechet.watchious.host

import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.ScrollableDefaults
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.CompositingStrategy
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.lazy.TransformingLazyColumn
import androidx.wear.compose.foundation.lazy.TransformingLazyColumnDefaults
import androidx.wear.compose.foundation.lazy.TransformingLazyColumnItemScope
import androidx.wear.compose.foundation.lazy.items
import androidx.wear.compose.foundation.lazy.rememberTransformingLazyColumnState
import androidx.wear.compose.foundation.rotary.RotaryScrollableDefaults
import androidx.wear.compose.material3.CircularProgressIndicator
import androidx.wear.compose.material3.CircularProgressIndicatorDefaults
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Picker
import androidx.wear.compose.material3.PickerDefaults
import androidx.wear.compose.material3.SurfaceTransformation
import androidx.wear.compose.material3.lazy.TransformationSpec
import androidx.wear.compose.material3.lazy.rememberTransformationSpec
import androidx.wear.compose.material3.lazy.transformedHeight
import androidx.wear.compose.material3.rememberPickerState
import kotlin.math.roundToInt

@Composable
internal fun WatchList(node: UiNode, dispatch: EventDispatch) {
    val state = rememberTransformingLazyColumnState()
    val crown = rememberScreenCrown(state)
    // What takes no place would otherwise become an empty row.
    val rows = node.listItems()
    val edges = LocalScreenEdges.current
    val toolbar = edges.toolbar
    // Also after the last row with a Transition has gone, as the others then still move. And where a swipe may remove a row.
    val rowsMove = remember { mutableStateOf(false) }
    if (!rowsMove.value && rows.any { it.node.hasTransition() || it.swipeView != null || it.virtualRows?.hasSwipeViews() == true }) {
        rowsMove.value = true
    }
    val items = rememberRows(listOfNotNull(edges.titleRow, toolbar.topRow) + rows + listOfNotNull(toolbar.bottomRow), rowsMove.value && canMove())
    val titleRow = (edges.titleRow ?: rows.firstOrNull())?.node
    val rowHeights = remember { RowHeights() }
    val shownItems by rememberUpdatedState(items)
    val scroll = remember(state) { ListScroll(state) { shownItems } }
    with(LocalDensity.current) {
        scroll.top = node.minimumTopPadding().toPx()
        scroll.bottom = node.minimumBottomPadding().toPx()
    }
    val followsEnd = rememberFollowsEnd(node, state, scroll, dispatch)
    // When rows come or go, or the title gets another height, the list holds on to the row in its middle. One at its top stays there
    // instead, as on watchOS: a footer that shows while the rows above it load would otherwise push the header off the screen.
    DisposableEffect(edges.title, items.map { it.node.id to it.virtualRows?.ids }) {
        // Not drawn yet, it may be about to return to where the user left it.
        val isDrawn = state.layoutInfo.totalItemsCount > 0
        if (followsEnd.value) {
            scroll.jumpToEnd()
        } else if (isDrawn && !state.canScrollBackward) {
            state.requestScrollToItem(0, TO_TOP)
        }
        onDispose {}
    }
    TellShownRows(state, items, dispatch)
    val roundArea = rememberRoundArea()
    val style = node.listStyle()
    val transformation = if (style == ListStyle.PLAIN) null else rememberTransformationSpec()
    val fling = if (style == ListStyle.CAROUSEL) TransformingLazyColumnDefaults.snapFlingBehavior(state) else ScrollableDefaults.flingBehavior()
    val crownTurn = if (style == ListStyle.CAROUSEL) RotaryScrollableDefaults.snapBehavior(state) else RotaryScrollableDefaults.behavior(state)
    EdgesScreenScaffold(state, crown, dispatch) { contentPadding: PaddingValues ->
        CompositionLocalProvider(LocalScreenCrown provides crown, LocalTakenSwipes provides LocalTakenSwipes.current + setOf("Up", "Down")) {
            RefreshableList(node, dispatch) {
                // The list's own crown handling, like ScrollView's, so that it can let a Picker have the crown.
                TransformingLazyColumn(
                    state = state,
                    contentPadding = contentPadding,
                    modifier = Modifier
                        .fillMaxSize()
                        .screenCrown(crown, crownTurn),
                    verticalArrangement = Arrangement.spacedBy(4.dp),
                    flingBehavior = fling,
                    rotaryScrollableBehavior = null,
                ) {
                    items.forEach { part ->
                        items(part.count, key = part::key) { index ->
                            val item = part.row(index)
                            val row = item.node
                            val isFirst = part === items.first() && index == 0
                            val isLast = part === items.last() && index == part.count - 1
                            val edgeModifier = if (isFirst || isLast) {
                                val top = row.minimumTopPadding()
                                val bottom = row.minimumBottomPadding()
                                val sides = roundArea?.edgeRowSides(
                                    row,
                                    top = if (isFirst) maxOf(top, contentPadding.calculateTopPadding()) else null,
                                    bottom = if (isLast) maxOf(bottom, contentPadding.calculateBottomPadding()) else null,
                                    padding = contentPadding.calculateLeftPadding(LocalLayoutDirection.current),
                                ) ?: Sides.None
                                Modifier.minimumVerticalContentPadding(top, bottom).insideOf(row) { sides }
                            } else {
                                Modifier
                            }
                            val movingModifier = if (rowsMove.value && canMove()) moving(item).then(edgeModifier) else edgeModifier
                            val rowModifier = if (transformation == null) movingModifier else movingModifier.then(transformed(transformation))
                            if (item.toolbarItems.isNotEmpty()) {
                                ToolbarRow(item.toolbarItems, dispatch, rowModifier)
                            } else if (row.type == "Virtualize") {
                                rowHeights.MissingRow(part.key(index), rowModifier)
                            } else {
                                CompositionLocalProvider(LocalIsEnabled provides (LocalIsEnabled.current && item.isEnabled)) {
                                    val measured = if (part.virtualRows != null) rowHeights.measured(part.key(index)) else Modifier
                                    if (item.swipeView == null) {
                                        ListRow(row, isFirst = part.node === titleRow, dispatch, rowModifier.then(measured))
                                    } else {
                                        SwipeableRow(item.swipeView, row, state.isScrollInProgress, dispatch, rowModifier.then(measured)) {
                                            ListRow(row, isFirst = false, dispatch, Modifier)
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}

private enum class ListStyle { ELLIPTICAL, PLAIN, CAROUSEL }

private fun UiNode.listStyle(): ListStyle = when (val style = attribute("Style")) {
    null, "Automatic", "Elliptical" -> ListStyle.ELLIPTICAL
    "Plain" -> ListStyle.PLAIN
    "Carousel" -> ListStyle.CAROUSEL
    else -> {
        reportUnknownValue(style, "Style", type)
        ListStyle.ELLIPTICAL
    }
}

// The list only knows from where a row comes that it has drawn with animateItem before. So when the first row with a Transition comes, the ones
// that are there already are drawn once more without it.
@Composable
private fun <T> rememberRows(rows: List<T>, areAnimated: Boolean): List<T> {
    val drawn = remember { DrawnRows<T>() }
    if (areAnimated && !drawn.areAnimated && drawn.rows.isNotEmpty()) {
        LaunchedEffect(Unit) {
            withFrameNanos {}
            drawn.areAnimated = true
        }
    } else {
        drawn.rows = rows
        drawn.areAnimated = areAnimated
    }
    return drawn.rows
}

private class DrawnRows<T> {
    var rows = emptyList<T>()
    var areAnimated by mutableStateOf(false)
}

// A List only builds the rows on the screen, and has its own way for them to come and go: they fade, whatever their Transition is.
@Composable
private fun TransformingLazyColumnItemScope.moving(item: ListItem): Modifier {
    val fade = if (item.node.hasTransition()) item.node.animation() ?: DEFAULT_ANIMATION else null
    return Modifier.animateItem(fadeInSpec = fade, placementSpec = DEFAULT_MOVE, fadeOutSpec = if (item.swipeView != null) fade ?: DEFAULT_ANIMATION else fade)
}

// Rows get smaller and fainter towards the top and bottom of the screen, as in the watch's own apps, and closer to each other by what they
// lose in height. The whole row does, whatever is in it, so its controls don't get a SurfaceTransformation of their own.
private fun TransformingLazyColumnItemScope.transformed(spec: TransformationSpec): Modifier =
    Modifier.transformedHeight(this, spec).graphicsLayer {
        with(SurfaceTransformation(spec)) { applyContainerTransformation() }
        // Material draws each row into a buffer of its size, which would cut off a control that is drawn away from its place. This does
        // it only for the rows that are fainter.
        compositingStrategy = CompositingStrategy.Auto
    }

// Far below the middle of the screen, where the list puts an item by itself. It corrects that to the top.
private const val TO_TOP = -1_000_000

private val RING_SIZE = 48.dp
private val SPINNER_SIZE = 32.dp

@Composable
internal fun WatchProgressView(node: UiNode, modifier: Modifier, fillWidth: Modifier) {
    val timer = node.timerInterval()
    val now = rememberNow(timer)
    val hasValue = timer != null || node.progress() != null
    val isLinear = when (val style = node.attribute("Style")) {
        "Linear" -> true
        // Automatic is the platform's own, a ring on Wear OS.
        "Circular", "Automatic", null -> false
        else -> {
            reportUnknownValue(style, "Style", node.type)
            false
        }
    }
    val value by rememberProgress(node, node.progress(), isBar = isLinear)
    // The indicators call only the first function they get, so it has to read the value itself.
    val progress = { node.timerInterval()?.fraction(now.longValue) ?: value.value?.coerceIn(0f, 1f) ?: 0f }
    val text = node.attribute("Text")
    Column(
        // The indicators themselves say nothing.
        modifier = modifier.semantics(mergeDescendants = true) {
            progressBarRangeInfo = when {
                // In whole percent: TalkBack hears of each change.
                timer != null -> ProgressBarRangeInfo((progress() * 100).roundToInt() / 100f, 0f..1f)
                // Where it goes, not each step on the way.
                hasValue -> ProgressBarRangeInfo(node.progress() ?: 0f, 0f..1f)
                else -> ProgressBarRangeInfo.Indeterminate
            }
        },
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(4.dp, Alignment.CenterVertically),
    ) {
        if (!text.isNullOrEmpty()) {
            WatchText(text, Modifier.silentIfSpoken(node), style = MaterialTheme.typography.bodySmall)
        }
        when {
            // An empty ring instead of one that turns.
            !hasValue && LocalIsAmbient.current ->
                ProgressRing({ 0f }, Modifier.size(SPINNER_SIZE.withTextSize), CircularProgressIndicatorDefaults.IndeterminateStrokeWidth)
            !hasValue -> CircularProgressIndicator(modifier = Modifier.size(SPINNER_SIZE.withTextSize))
            isLinear -> ProgressBar(progress, fillWidth)
            else -> {
                val side = listOfNotNull(node.dimension("WidthRequest"), node.dimension("HeightRequest"), RING_SIZE.withTextSize).min()
                ProgressRing(
                    progress = progress,
                    modifier = Modifier.size(side),
                    strokeWidth = if (side < RING_SIZE) side / 6 else CircularProgressIndicatorDefaults.largeStrokeWidth,
                )
            }
        }
    }
}

private val WHEEL_WIDTH = 120.dp
private val WHEEL_HEIGHT = 100.dp

// Of the screen's height, so that all of it can be seen at once.
private const val LARGEST_WHEEL = 0.6f

private fun UiNode.progress(): Float? = attribute("Value")?.toFloatOrNull()

@Composable
internal fun WatchPicker(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val items = node.attribute("Items")?.takeIf { it.isNotEmpty() }?.split('\n').orEmpty()
    if (items.isEmpty()) {
        return
    }

    val selectedIndex = (node.attribute("SelectedIndex")?.toIntOrNull() ?: 0).coerceIn(0, items.size - 1)
    val state = rememberPickerState(
        initialNumberOfOptions = items.size,
        initiallySelectedIndex = selectedIndex,
        shouldRepeatOptions = false,
    )
    LaunchedEffect(items.size) { state.numberOfOptions = items.size }
    LaunchedEffect(selectedIndex) {
        if (!state.isScrollInProgress && state.selectedOptionIndex != selectedIndex) {
            state.scrollToOption(selectedIndex)
        }
    }
    // Reported once the wheel settles: while it turns, the selected option passes every option on the way, and
    // C# answering each of them would move the wheel under the user's finger. Only after a turn: the clamped first
    // value, or the one the wheel takes when Items shrink, isn't the user's choice, and SwiftUI reports neither.
    LaunchedEffect(state) {
        var hasTurned = false
        snapshotFlow { state.isScrollInProgress to state.selectedOptionIndex }
            .collect { (isScrolling, index) ->
                if (isScrolling) {
                    hasTurned = true
                } else if (hasTurned) {
                    hasTurned = false
                    if (index != node.attribute("SelectedIndex")?.toIntOrNull()) {
                        node.dispatch("selected", index.toString(), dispatch)
                    }
                }
            }
    }

    val text = node.attribute("Text")
    val name = (node.spokenText() ?: text)?.takeIf { it.isNotEmpty() }
    val wheelHeight = minOf(WHEEL_HEIGHT.withTextSize, LocalConfiguration.current.screenHeightDp.dp * LARGEST_WHEEL)
    val isEnabled = LocalIsEnabled.current
    Column(
        modifier = if (isEnabled) modifier else modifier.alpha(DISABLED_ALPHA),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center,
    ) {
        if (!text.isNullOrEmpty()) {
            // The wheel says it.
            WatchText(text, Modifier.clearAndSetSemantics {}, style = MaterialTheme.typography.bodySmall)
        }
        // The crown turns the wheel once it is touched (pickerCrown); Picker's own crown handling waits for a focus that a
        // screen with a scrolling list never gives it.
        Picker(
            state = state,
            contentDescription = { listOfNotNull(name, items.getOrNull(state.selectedOptionIndex)).joinToString(", ") },
            modifier = Modifier
                .then(if (node.dimension("WidthRequest") == null) Modifier.width(WHEEL_WIDTH.withTextSize) else Modifier.fillMaxWidth())
                .then(if (node.dimension("HeightRequest") == null) Modifier.height(wheelHeight) else Modifier.weight(1f))
                .then(if (isEnabled) Modifier.pickerCrown(PickerDefaults.rotarySnapBehavior(state)) else Modifier)
                .fadeOutAtTopAndBottom(),
            // It would draw the theme's background over the options at the top and bottom, whatever is behind the picker.
            gradientRatio = 0f,
            userScrollEnabled = isEnabled,
            rotaryScrollableBehavior = null,
        ) { optionIndex ->
            WatchText(items[optionIndex], style = MaterialTheme.typography.titleMedium)
        }
    }
}

private fun Modifier.fadeOutAtTopAndBottom(): Modifier = this
    .graphicsLayer(compositingStrategy = CompositingStrategy.Offscreen)
    .drawWithContent {
        drawContent()
        drawRect(
            Brush.verticalGradient(
                0f to Color.Transparent,
                PickerDefaults.GradientRatio to Color.Black,
                1f - PickerDefaults.GradientRatio to Color.Black,
                1f to Color.Transparent,
            ),
            blendMode = BlendMode.DstIn,
        )
    }
