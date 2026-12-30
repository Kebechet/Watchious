package com.kebechet.watchious.host

import android.util.Log
import androidx.compose.foundation.MutatePriority
import androidx.compose.foundation.gestures.FlingBehavior
import androidx.compose.foundation.gestures.ScrollScope
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.gestures.awaitHorizontalTouchSlopOrCancellation
import androidx.compose.foundation.gestures.horizontalDrag
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.requiredWidthIn
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshots.Snapshot
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.positionChange
import androidx.compose.ui.input.pointer.util.VelocityTracker
import androidx.compose.ui.input.pointer.util.addPointerInputChange
import androidx.compose.ui.layout.IntrinsicMeasurable
import androidx.compose.ui.layout.IntrinsicMeasureScope
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.layout.Measurable
import androidx.compose.ui.layout.MeasureResult
import androidx.compose.ui.layout.MeasureScope
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.node.LayoutModifierNode
import androidx.compose.ui.node.ModifierNodeElement
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.testTag
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.GestureInclusion
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.RevealState
import androidx.wear.compose.material3.RevealValue
import androidx.wear.compose.material3.SwipeToReveal
import androidx.wear.compose.material3.SwipeToRevealDefaults
import androidx.wear.compose.material3.rememberRevealState
import kotlinx.coroutines.launch

// A List's row in a SwipeView (SwipeView.cs), whose actions a swipe to the left shows. A swipe to the right goes back on Wear OS, so the
// actions of both sides are at the row's end, and Material has a place for two.
private const val MOST_ACTIONS = 2

private val TEXT_WIDTH = 52.dp

internal class RowActions(val row: UiNode, val actions: List<CustomAccessibilityAction>)

// Of the row around a control.
internal val LocalRowActions = compositionLocalOf<RowActions?> { null }

internal fun UiNode.isSwipeItems(): Boolean = type == "RightItems" || type == "LeftItems"

private fun UiNode.swipeItems(): List<UiNode> = listOf("RightItems", "LeftItems").flatMap { side ->
    children.filter { it.type == side }.flatMap { it.children }.filter { it.type == "SwipeItem" && !it.isInvisible() }
}

@Composable
internal fun SwipeableRow(
    swipeView: UiNode,
    row: UiNode,
    isScrolling: Boolean,
    dispatch: EventDispatch,
    modifier: Modifier,
    content: @Composable () -> Unit,
) {
    val items = if (row.isPlaceholder() || LocalIsPlaceholder.current || !LocalIsEnabled.current) emptyList() else swipeView.swipeItems()
    LaunchedEffect(items.size) {
        if (items.size > MOST_ACTIONS) {
            Log.w(LOG_TAG, "A SwipeView has ${items.size} actions, of which Wear OS shows the first $MOST_ACTIONS")
        }
    }
    val spokenActions = items.map { item ->
        CustomAccessibilityAction(item.attribute("Text").orEmpty()) {
            item.dispatch("click", null, dispatch)
            true
        }
    }
    CompositionLocalProvider(LocalRowActions provides RowActions(row, spokenActions)) {
        if (items.isEmpty()) {
            Box(modifier) { content() }
        } else {
            RevealingRow(swipeView, items, isScrolling, dispatch, modifier, content)
        }
    }
}

@Composable
private fun RevealingRow(
    swipeView: UiNode,
    items: List<UiNode>,
    isScrolling: Boolean,
    dispatch: EventDispatch,
    modifier: Modifier,
    content: @Composable () -> Unit,
) {
    val state = rememberRevealState()
    val scope = rememberCoroutineScope()
    val isAmbient = LocalIsAmbient.current
    LaunchedEffect(isScrolling, isAmbient) {
        if ((isScrolling || isAmbient) && state.currentValue != RevealValue.Covered) {
            // Not in this effect, which ends with the scrolling and would leave the row half open.
            scope.launch { state.animateTo(RevealValue.Covered) }
        }
    }
    val invoke: (UiNode) -> Unit = { item ->
        item.dispatch("click", null, dispatch)
        scope.launch {
            // Not a row that the page has removed, which fades out where it is.
            withFrameNanos {}
            if (!swipeView.isRemoved) {
                state.animateTo(RevealValue.Covered)
            }
        }
    }
    var rowHeight by remember { mutableIntStateOf(0) }
    val buttonHeight = with(LocalDensity.current) { rowHeight.toDp() }.coerceIn(ButtonDefaults.Height, SwipeToRevealDefaults.LargeActionButtonHeight)
    val first = items[0]
    val second = items.getOrNull(1)
    // Around it, as Material gives its longer way of the finger to its own modifiers.
    Box(modifier.then(WidthAskedWithoutChanges).revealedBySwipe(state)) {
        SwipeToReveal(
            primaryAction = {
                PrimaryActionButton(
                    onClick = { invoke(first) },
                    icon = { ActionIcon(first) },
                    text = { if (first.hasIcon()) WatchText(first.attribute("Text").orEmpty(), Modifier.clearAndSetSemantics {}) },
                    modifier = Modifier.action(first).height(buttonHeight),
                    containerColor = first.actionColor(),
                    contentColor = first.actionContentColor(),
                )
            },
            onSwipePrimaryAction = { invoke(first) },
            secondaryAction = if (second == null) null else ({
                SecondaryActionButton(
                    onClick = { invoke(second) },
                    icon = { ActionIcon(second) },
                    modifier = Modifier.action(second).height(buttonHeight),
                    containerColor = second.actionColor(),
                    contentColor = second.actionContentColor(),
                )
            }),
            revealState = state,
            gestureInclusion = NoGestures,
        ) {
            Box(Modifier.onSizeChanged { rowHeight = it.height }) { content() }
        }
    }
}

// Material's own gesture also takes a covered row's swipes to the right, although nothing is there, and it lets the finger go further than the
// page before it does. So it would be a matter of chance whether a swipe belongs to the row or to the page. This one leaves those to the right
// to the page, which goes back, and is asked before the page for all others.
@Composable
private fun Modifier.revealedBySwipe(state: RevealState): Modifier {
    val scope = rememberCoroutineScope()
    val flingBehavior = SwipeToRevealDefaults.flingBehavior(state)
    // The actions are at the right side in every language, but in a right-to-left one Material counts the way to them upwards.
    val direction = if (LocalLayoutDirection.current == LayoutDirection.Rtl) -1 else 1
    return pointerInput(state, flingBehavior, direction) {
        awaitEachGesture {
            val down = awaitFirstDown(requireUnconsumed = false)
            if (state.currentValue == RevealValue.RightRevealed) {
                return@awaitEachGesture
            }
            val isCovered = state.currentValue == RevealValue.Covered
            val velocity = VelocityTracker().also { it.addPointerInputChange(down) }
            val start = awaitHorizontalTouchSlopOrCancellation(down.id) { change, overSlop ->
                velocity.addPointerInputChange(change)
                if (!isCovered || overSlop < 0) {
                    change.consume()
                    state.dispatchRawDelta(overSlop * direction)
                }
            } ?: return@awaitEachGesture
            val isLetGo = horizontalDrag(start.id) { change ->
                velocity.addPointerInputChange(change)
                state.dispatchRawDelta(change.positionChange().x * direction)
                change.consume()
            }
            val speed = if (isLetGo) velocityOfLiftedFinger(velocity).x * direction else 0f
            scope.launch { state.settle(flingBehavior, speed) }
        }
    }
}

private suspend fun RevealState.settle(flingBehavior: FlingBehavior, speed: Float) {
    drag(MutatePriority.UserInput) {
        val dragScope = this
        val scrollScope = object : ScrollScope {
            override fun scrollBy(pixels: Float): Float {
                val before = offset
                dragScope.dragTo(before + pixels)
                return offset - before
            }
        }
        with(flingBehavior) { scrollScope.performFling(speed) }
    }
}

// A row at the screen's edge is asked how narrow it can be before it is measured (insideOf). SwipeToReveal of Wear Compose 1.8.0-beta01 moves its
// anchors to that width as well, and back once it is measured, so each of the two would draw the list once more, forever.
private object WidthAskedWithoutChanges : ModifierNodeElement<WidthAskedWithoutChanges.Node>() {
    override fun create() = Node()

    override fun update(node: Node) = Unit

    override fun hashCode(): Int = System.identityHashCode(this)

    override fun equals(other: Any?): Boolean = other === this

    class Node : Modifier.Node(), LayoutModifierNode {
        override fun MeasureScope.measure(measurable: Measurable, constraints: Constraints): MeasureResult {
            val placeable = measurable.measure(constraints)
            return layout(placeable.width, placeable.height) { placeable.place(0, 0) }
        }

        override fun IntrinsicMeasureScope.minIntrinsicWidth(measurable: IntrinsicMeasurable, height: Int): Int {
            val changes = Snapshot.takeMutableSnapshot()
            try {
                return changes.enter { measurable.minIntrinsicWidth(height) }
            } finally {
                changes.dispose()
            }
        }
    }
}

private object NoGestures : GestureInclusion {
    override fun ignoreGestureStart(offset: Offset, layoutCoordinates: LayoutCoordinates): Boolean = true
}

@Composable
private fun ActionIcon(item: UiNode) {
    val text = item.attribute("Text").orEmpty()
    if (item.hasIcon()) {
        WatchIcon(item, ButtonDefaults.IconSize, contentDescription = text)
    } else {
        // Material's place for the icon is narrower than the button.
        WatchText(text, Modifier.requiredWidthIn(max = TEXT_WIDTH), style = MaterialTheme.typography.labelSmall, maxLines = 1, canBeCut = true)
    }
}

private fun Modifier.action(item: UiNode): Modifier {
    val automationId = item.attribute("AutomationId") ?: return this
    return semantics { testTag = automationId }
}

// Material's own for a deletion and for its second action.
@Composable
private fun UiNode.actionColor(): Color = attribute("Background")?.let { parseColor(it) }
    ?: if (isDestructive()) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.surfaceContainer

@Composable
private fun UiNode.actionContentColor(): Color = attribute("TextColor")?.let { parseColor(it) }
    ?: if (isDestructive()) MaterialTheme.colorScheme.onError else MaterialTheme.colorScheme.onSurface

private fun UiNode.isDestructive(): Boolean = attribute("IsDestructive") == "true"

// What TalkBack offers for the row instead of the swipe. On the control itself, as it only offers those of what it reads.
@Composable
internal fun Modifier.rowActions(node: UiNode): Modifier {
    val actions = LocalRowActions.current?.takeIf { it.row === node }?.actions
    return if (actions.isNullOrEmpty()) this else semantics(mergeDescendants = true) { customActions = actions }
}
