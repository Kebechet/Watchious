package com.kebechet.watchious.host

import android.util.Log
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
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.testTag
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.MaterialTheme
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
            state.animateTo(RevealValue.Covered)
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
        modifier = modifier,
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
    ) {
        Box(Modifier.onSizeChanged { rowHeight = it.height }) { content() }
    }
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
