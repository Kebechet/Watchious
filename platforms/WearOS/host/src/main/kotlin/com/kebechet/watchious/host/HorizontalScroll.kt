package com.kebechet.watchious.host

import androidx.compose.foundation.MutatePriority
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.gestures.ScrollableDefaults
import androidx.compose.foundation.gestures.animateScrollBy
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.gestures.awaitHorizontalTouchSlopOrCancellation
import androidx.compose.foundation.gestures.horizontalDrag
import androidx.compose.foundation.gestures.stopScroll
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.rememberScrollState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.State
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.positionChange
import androidx.compose.ui.input.pointer.util.VelocityTracker
import androidx.compose.ui.input.pointer.util.addPointerInputChange
import androidx.compose.ui.layout.IntrinsicMeasurable
import androidx.compose.ui.layout.IntrinsicMeasureScope
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.layout.Measurable
import androidx.compose.ui.layout.MeasurePolicy
import androidx.compose.ui.layout.MeasureResult
import androidx.compose.ui.layout.MeasureScope
import androidx.compose.ui.layout.layout
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.LocalViewConfiguration
import androidx.compose.ui.semantics.scrollBy
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.offset
import kotlin.math.abs
import kotlin.math.roundToInt
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.launch

// How much of its content a horizontal ScrollView shows, in pixels. A control in it is as wide as it wants, but no wider than this: a long text
// wraps instead of going on in one line. Null anywhere else.
internal val LocalScrolledWidth = compositionLocalOf<State<Int>?> { null }

// The page, or the tab of a TabView, that a control is on.
internal class ScreenArea {
    var coordinates: LayoutCoordinates? = null
}

internal val LocalScreenArea = compositionLocalOf<ScreenArea?> { null }

// How far it is from a control to the left and the right edge of the screen, in pixels.
private data class Reach(val left: Int, val right: Int) {
    companion object {
        val None = Reach(0, 0)
    }
}

// A ScrollView with a horizontal Orientation (ScrollView.cs): its controls are beside each other.
@Composable
internal fun WatchHorizontalScrollView(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val state = rememberScrollState(if (node.startsAtEnd()) Int.MAX_VALUE else 0)
    val direction = LocalLayoutDirection.current
    val scroll = remember(state, direction) { ScrollViewScroll(state, direction) }
    rememberFollowsEnd(node, state, scroll, dispatch)

    var reach by remember { mutableStateOf(Reach.None) }
    val padding = if (node.reachesScreenEdges()) reach else Reach.None
    val area = LocalScreenArea.current
    val shownWidth = remember { mutableIntStateOf(Constraints.Infinity) }
    val touch = LocalViewConfiguration.current
    val earlyTouch = remember(touch) { EarlyTouch(touch, share = 0.7f) }
    // A TabView around it waits for less than a finger's usual way, too.
    CompositionLocalProvider(LocalViewConfiguration provides earlyTouch) {
        val swiped = Modifier.scrolledBySwipe(state)
        Layout(
            content = {
                Box(swiped, propagateMinConstraints = true) {
                    CompositionLocalProvider(
                        LocalViewConfiguration provides touch,
                        LocalScrolledWidth provides shownWidth,
                        LocalTakenSwipes provides LocalTakenSwipes.current + setOf("Left", "Right"),
                    ) {
                        val content = Modifier
                            .scrolledByTalkBack(state)
                            .horizontalScroll(state, enabled = false)
                            .onGloballyPositioned { scroll.content = it }
                            .padding(padding)
                            .containerPadding(node)
                        HStackLayout(node, DEFAULT_SPACING.dp, dispatch, content)
                    }
                }
            },
            modifier = modifier.onGloballyPositioned { view -> area?.reachFrom(view)?.let { if (it.isOther(reach)) reach = it } },
            measurePolicy = remember(padding) {
                RowPolicy(padding) { width ->
                    shownWidth.intValue = width
                    scroll.start = (if (direction == LayoutDirection.Ltr) padding.left else padding.right).toFloat()
                    scroll.end = (if (direction == LayoutDirection.Ltr) padding.right else padding.left).toFloat()
                }
            },
        )
    }
}

// As wide as its place, or as its content where that is less in a row. What scrolls is wider than it looks: it goes on up to the screen's edges.
private class RowPolicy(private val padding: Reach, private val onMeasured: (width: Int) -> Unit) : MeasurePolicy {
    override fun MeasureScope.measure(measurables: List<Measurable>, constraints: Constraints): MeasureResult {
        val beside = if (constraints.hasFixedWidth) padding else Reach.None
        if (constraints.hasBoundedWidth) {
            onMeasured(constraints.maxWidth)
        }
        val content = measurables.single().measure(constraints.offset(horizontal = beside.left + beside.right))
        return layout(content.width - beside.left - beside.right, content.height) { content.place(-beside.left, 0) }
    }

    override fun IntrinsicMeasureScope.minIntrinsicWidth(measurables: List<IntrinsicMeasurable>, height: Int): Int = 0

    override fun IntrinsicMeasureScope.maxIntrinsicWidth(measurables: List<IntrinsicMeasurable>, height: Int): Int = measurables.single().maxIntrinsicWidth(height)

    override fun IntrinsicMeasureScope.minIntrinsicHeight(measurables: List<IntrinsicMeasurable>, width: Int): Int = measurables.single().minIntrinsicHeight(width)

    override fun IntrinsicMeasureScope.maxIntrinsicHeight(measurables: List<IntrinsicMeasurable>, width: Int): Int = measurables.single().maxIntrinsicHeight(width)
}

private fun Modifier.padding(reach: Reach): Modifier = layout { measurable, constraints ->
    val width = reach.left + reach.right
    val placeable = measurable.measure(constraints.offset(horizontal = -width))
    layout(placeable.width + width, placeable.height) { placeable.place(reach.left, 0) }
}

// Only where nothing is beside it, and nothing cuts it off or draws a background that its content would go beyond.
private fun UiNode.reachesScreenEdges(): Boolean = attribute("Background") == null && attribute("WidthRequest") == null && !keepsOwnWidth() &&
    generateSequence(parent) { it.parent }.takeWhile { it.type != "Page" && it.type != "Tab" }.all { it.spansScreen() && it.attributes["Background"] == null }

private fun ScreenArea.reachFrom(view: LayoutCoordinates): Reach? {
    val page = coordinates?.takeIf { it.isAttached } ?: return null
    // A List draws its rows smaller near the screen's edge, around their middle.
    val left = (page.localBoundingBoxOf(view, clipBounds = false).center.x - view.size.width / 2f).roundToInt()
    val right = page.size.width - left - view.size.width
    // In a child that a ViewThatFits doesn't show now it is far beside the screen.
    return if (left < page.size.width) Reach(left.coerceAtLeast(0), right.coerceAtLeast(0)) else null
}

// By more than the rounding of a row that is drawn smaller.
private fun Reach.isOther(before: Reach): Boolean = abs(left - before.left) > 1 || abs(right - before.right) > 1

// horizontalScroll does this only together with its own gesture.
@Composable
private fun Modifier.scrolledByTalkBack(state: ScrollState): Modifier {
    val scope = rememberCoroutineScope()
    return semantics {
        scrollBy { x, _ ->
            scope.launch { state.animateScrollBy(x) }
            true
        }
    }
}

// Compose's own gesture also takes a swipe that has nothing to scroll. This one leaves it to what is around: the page, which goes back on one to
// the right, or a TabView.
@Composable
private fun Modifier.scrolledBySwipe(state: ScrollState): Modifier {
    val scope = rememberCoroutineScope()
    val flingBehavior = ScrollableDefaults.flingBehavior()
    val takenAround by rememberUpdatedState(LocalTakenSwipes.current)
    // In a right-to-left layout a finger that goes to the right shows what comes next.
    val direction = if (LocalLayoutDirection.current == LayoutDirection.Rtl) 1 else -1
    return pointerInput(state, flingBehavior, direction) {
        awaitEachGesture {
            val down = awaitFirstDown(requireUnconsumed = false, pass = PointerEventPass.Initial)
            if (state.isScrollInProgress) {
                // The finger stops it, and presses no button.
                down.consume()
                scope.launch { state.stopScroll(MutatePriority.UserInput) }
            }
            // The rest of the same event, which a button consumes.
            awaitPointerEvent()
            val velocity = VelocityTracker().also { it.addPointerInputChange(down) }
            val moves = Channel<Float>(Channel.UNLIMITED)
            val start = awaitHorizontalTouchSlopOrCancellation(down.id) { change, overSlop ->
                velocity.addPointerInputChange(change)
                val canScroll = if (overSlop * direction > 0) state.canScrollForward else state.canScrollBackward
                if (canScroll || (if (overSlop > 0) "Right" else "Left") !in takenAround) {
                    change.consume()
                    moves.trySend(overSlop * direction)
                }
            } ?: return@awaitEachGesture
            var speed = 0f
            scope.launch {
                state.scroll(MutatePriority.UserInput) {
                    for (move in moves) {
                        scrollBy(move)
                    }
                    with(flingBehavior) { performFling(speed) }
                }
            }
            val isLetGo = horizontalDrag(start.id) { change ->
                velocity.addPointerInputChange(change)
                moves.trySend(change.positionChange().x * direction)
                change.consume()
            }
            speed = if (isLetGo) velocityOfLiftedFinger(velocity).x * direction else 0f
            moves.close()
        }
    }
}
