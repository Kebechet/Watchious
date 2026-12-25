package com.kebechet.watchious.host

import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.onVisibilityChanged
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.CompactButton
import androidx.wear.compose.material3.EdgeButton
import androidx.wear.compose.material3.FilledTonalIconButton
import androidx.wear.compose.material3.IconButtonDefaults
import androidx.wear.compose.material3.Text
import androidx.wear.compose.material3.onehandedgesture.OneHandedGestureAction
import androidx.wear.compose.material3.onehandedgesture.OneHandedGestureClickIndicator
import androidx.wear.compose.material3.onehandedgesture.OneHandedGestureClickIndicatorState
import androidx.wear.compose.material3.onehandedgesture.OneHandedGesturePriority
import androidx.wear.compose.material3.onehandedgesture.oneHandedGesture
import androidx.wear.compose.material3.onehandedgesture.rememberOneHandedGestureConfiguration
import androidx.wear.compose.material3.touchTargetAwareSize
import kotlinx.coroutines.launch

private val ITEM_SPACING = 4.dp

// Of the rows that a page's items get above and below its content, which no control from C# has.
private const val TOP_ROW_ID = -1
private const val BOTTOM_ROW_ID = -2

internal const val TOOLBAR_ROW_TYPE = "ToolbarRow"

// isEnabled: whether neither the item nor a control around it is disabled.
internal data class ToolbarItem(val node: UiNode, val isEnabled: Boolean)

// What a page's ToolbarItems become (ToolbarItemPlacement in C#): the edge button, and rows above and below the content.
internal data class Toolbar(val primary: ToolbarItem?, val top: List<ToolbarItem>, val bottom: List<ToolbarItem>) {
    val topRow: ListItem? = row(TOP_ROW_ID, top)
    val bottomRow: ListItem? = row(BOTTOM_ROW_ID, bottom)

    val items: List<ToolbarItem> get() = listOfNotNull(primary) + top + bottom

    private fun row(id: Int, items: List<ToolbarItem>): ListItem? =
        if (items.isEmpty()) null else ListItem(UiNode(id, TOOLBAR_ROW_TYPE), isEnabled = true, items)

    companion object {
        val None = Toolbar(null, emptyList(), emptyList())

        // Each further item of a place that holds one is shown at the bottom, as on watchOS, whose bars have no more room.
        fun of(items: List<ToolbarItem>): Toolbar {
            val primary = items.firstOrNull { it.placement() == null }
            val leading = items.firstOrNull { it.placement() == "TopLeading" }
            val trailing = items.firstOrNull { it.placement() == "TopTrailing" }
            val placed = listOfNotNull(primary, leading, trailing)
            return Toolbar(primary, listOfNotNull(leading, trailing), items - placed.toSet())
        }
    }
}

// Null is Primary, the default.
private fun ToolbarItem.placement(): String? = when (val placement = node.attribute("Placement")) {
    null, "TopLeading", "TopTrailing", "Bottom" -> placement
    else -> {
        reportUnknownValue(placement, "Placement", node.type)
        null
    }
}

// The space to the content above or below it, where its container has none.
internal val TOP_ROW_PADDING = PaddingValues(bottom = ITEM_SPACING)
internal val BOTTOM_ROW_PADDING = PaddingValues(top = ITEM_SPACING)

@Composable
internal fun ToolbarRow(items: List<ToolbarItem>, dispatch: EventDispatch, modifier: Modifier = Modifier) {
    FlowRow(
        modifier = modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(ITEM_SPACING, Alignment.CenterHorizontally),
        verticalArrangement = Arrangement.spacedBy(ITEM_SPACING, Alignment.CenterVertically),
        itemVerticalAlignment = Alignment.CenterVertically,
    ) {
        items.forEach { item -> key(item.node.id) { ToolbarButton(item, dispatch) } }
    }
}

@Composable
private fun ToolbarButton(item: ToolbarItem, dispatch: EventDispatch) {
    val onClick = { item.node.dispatch("click", null, dispatch) }
    val text = item.node.attribute("Text")
    if (item.showsIcon()) {
        // As high as a CompactButton, with the same space for the finger around it.
        FilledTonalIconButton(
            onClick = onClick,
            modifier = Modifier.accessibility(item.node).touchTargetAwareSize(IconButtonDefaults.ExtraSmallButtonSize),
            enabled = item.isEnabled,
            border = ambientBorder(item.isEnabled),
        ) {
            WatchIcon(
                item.node,
                side = IconButtonDefaults.iconSizeFor(IconButtonDefaults.ExtraSmallButtonSize),
                contentDescription = item.spokenIcon(),
            )
        }
    } else {
        CompactButton(
            onClick = onClick,
            Modifier.accessibility(item.node),
            enabled = item.isEnabled,
            colors = ButtonDefaults.filledTonalButtonColors(),
            border = ambientBorder(item.isEnabled),
        ) {
            Text(text.orEmpty(), Modifier.silentIfSpoken(item.node), maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }
}

// The text stands in for an icon that isn't found.
@Composable
private fun ToolbarItem.showsIcon(): Boolean = node.hasIcon() && (node.icon() != null || node.attribute("Text").isNullOrEmpty())

private fun ToolbarItem.spokenIcon(): String? =
    if (node.spokenText() != null) null else node.attribute("Text")?.takeIf { it.isNotEmpty() } ?: node.iconName()

// The page's main action, which the watch's one-handed gesture triggers too while the button is on the screen.
@Composable
internal fun BoxScope.PrimaryButton(item: ToolbarItem, dispatch: EventDispatch) {
    val onClick = { item.node.dispatch("click", null, dispatch) }
    val text = item.node.attribute("Text")
    val gesture = rememberOneHandedGestureConfiguration(OneHandedGestureAction.Primary, priority = OneHandedGesturePriority.Clickable)
    val hint = remember { OneHandedGestureClickIndicatorState() }
    val scope = rememberCoroutineScope()
    val interactions = remember { MutableInteractionSource() }
    var isShown by remember { mutableStateOf(false) }
    val gestureModifier = if (isShown && item.isEnabled) {
        Modifier.oneHandedGesture(
            gestureConfiguration = gesture,
            onGestureLabel = text,
            interactionSource = interactions,
            onGestureAvailable = { scope.launch { hint.showIndicator() } },
            onGesture = { onClick() },
        )
    } else {
        Modifier
    }
    EdgeButton(
        onClick = onClick,
        modifier = Modifier.accessibility(item.node).onVisibilityChanged { isShown = it }.then(gestureModifier),
        enabled = item.isEnabled,
        colors = if (LocalIsAmbient.current) ButtonDefaults.outlinedButtonColors() else ButtonDefaults.buttonColors(),
        border = ambientBorder(item.isEnabled),
        interactionSource = interactions,
    ) {
        OneHandedGestureClickIndicator(gesture, hint) {
            if (item.showsIcon()) {
                WatchIcon(item.node, side = null, contentDescription = item.spokenIcon())
            } else {
                Text(text.orEmpty(), Modifier.silentIfSpoken(item.node))
            }
        }
    }
}
