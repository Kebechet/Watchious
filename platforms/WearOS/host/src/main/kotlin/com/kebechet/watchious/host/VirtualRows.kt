package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.height
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.layout
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.lazy.TransformingLazyColumnState

// The rows of a Virtualize (Virtualize.cs) in a List. C# sends an id for each of its items, and the content of only those near the screen,
// which the host tells it.
internal class VirtualRows(private val node: UiNode, private val isEnabled: Boolean) {
    val ids = node.attribute("ItemIds").orEmpty()
    private val itemIds = parseIds(ids)

    val count: Int get() = itemIds.size

    fun indexOf(itemId: Int): Int? = itemIds.indexOf(itemId).takeIf { it >= 0 }

    // Of an item, so that the list finds the row that it shows again when others come or go above it.
    fun key(index: Int): Any = "${node.id}:${itemIds[index]}"

    // To be read where the row is drawn: the content comes and goes while the user scrolls, and the other rows stay as they are.
    fun row(index: Int): ListItem {
        val id = itemIds[index].toString()
        val item = node.children.firstOrNull { it.attribute("ItemId") == id }
        return item?.onlyControl()?.rowItem(isEnabled) ?: ListItem(node, isEnabled)
    }

    fun hasSwipeViews(): Boolean = node.children.firstOrNull()?.onlyControl()?.type == "SwipeView"
}

// "1001-1020,1-1000"
internal fun parseIds(ranges: String): IntArray {
    if (ranges.isEmpty()) {
        return IntArray(0)
    }
    val parts = ranges.split(',').map { range ->
        val start = range.substringBefore('-').toInt()
        start..range.substringAfter('-', range).toInt()
    }
    val ids = IntArray(parts.sumOf { it.count() })
    var index = 0
    for (part in parts) {
        for (id in part) {
            ids[index++] = id
        }
    }
    return ids
}

// The height of a row whose content isn't there, when the user scrolls faster than C# sends it: the one it had, or that of the row drawn last.
internal class RowHeights {
    private val byKey = mutableMapOf<Any, Int>()
    private var last: Int? = null

    fun measured(key: Any): Modifier = Modifier.layout { measurable, constraints ->
        val placeable = measurable.measure(constraints)
        byKey[key] = placeable.height
        last = placeable.height
        layout(placeable.width, placeable.height) { placeable.place(0, 0) }
    }

    @Composable
    fun MissingRow(key: Any, modifier: Modifier) {
        Spacer(modifier.layout { measurable, constraints ->
            val height = constraints.constrainHeight(byKey[key] ?: last ?: DEFAULT_HEIGHT.roundToPx())
            val placeable = measurable.measure(constraints.copy(minHeight = height, maxHeight = height))
            layout(placeable.width, placeable.height) { placeable.place(0, 0) }
        })
    }
}

// Of a Button.
private val DEFAULT_HEIGHT = 52.dp

// Tells each Virtualize in a List which of its rows are on the screen, and again once it has other items: C# has only guessed where they are
// now.
@Composable
internal fun TellShownRows(state: TransformingLazyColumnState, parts: List<ListItem>, dispatch: EventDispatch) {
    val shownParts by rememberUpdatedState(parts)
    val tell by rememberUpdatedState(dispatch)
    LaunchedEffect(state) {
        val told = mutableMapOf<UiNode, ShownRows>()
        snapshotFlow { shownRows(shownParts, state.layoutInfo.visibleItems.map { it.index to it.key }) }.collect { shown ->
            shown.filter { told[it.node] != it }.forEach {
                told[it.node] = it
                it.node.dispatch("range", "${it.first} ${it.last}", tell)
            }
        }
    }
}

private data class ShownRows(val node: UiNode, val ids: String, val first: Int, val last: Int)

private fun shownRows(parts: List<ListItem>, visibleItems: List<Pair<Int, Any>>): List<ShownRows> {
    var start = 0
    return parts.mapNotNull { part ->
        val shown = visibleItems.map { (index, key) -> index - start to key }.filter { (index, _) -> index in 0..<part.count }
        start += part.count
        // The list may not have measured the changed items yet, and shows the ones before them.
        val isMeasured = shown.all { (index, key) -> part.key(index) == key }
        if (part.virtualRows == null || shown.isEmpty() || !isMeasured) {
            null
        } else {
            ShownRows(part.node, part.virtualRows.ids, shown.minOf { it.first }, shown.maxOf { it.first })
        }
    }
}
