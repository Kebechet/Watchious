package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.layout.Measurable
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.constrainWidth

internal const val BESIDE_SCREEN = 100_000

// All its children are composed, and only the one that fits is on the screen. The others are far beside it, where they are neither drawn
// nor heard: they still learn how much of the round screen's width there is where they would be (withinRoundScreen), so one can fit
// once its place changes. Composing them only when they are measured (SubcomposeLayout) would keep the stacks around it from asking
// how wide it wants to be.
@Composable
internal fun WatchViewThatFits(node: UiNode, dispatch: EventDispatch, parent: LayoutParent, modifier: Modifier) {
    val children = node.children.filterNot { it.takesNoPlace() }
    val axes = node.attribute("Axes")
    val hasToFitWidth = axes == null || "Horizontal" in axes
    val hasToFitHeight = axes == null || "Vertical" in axes
    val childParent = if (parent == LayoutParent.ROW) LayoutParent.ROW else LayoutParent.COLUMN
    Layout(
        content = {
            children.forEach { child ->
                key(child.id) { Box(Modifier.withinRoundScreen(child, childParent)) { RenderNode(child, dispatch, childParent) } }
            }
        },
        modifier = modifier,
    ) { measurables, constraints ->
        val fits = { child: UiNode, measurable: Measurable ->
            val fitsWidth = !hasToFitWidth || !constraints.hasBoundedWidth || child.scrolls() ||
                measurable.maxIntrinsicWidth(Constraints.Infinity) <= constraints.maxWidth
            val fitsHeight = !hasToFitHeight || !constraints.hasBoundedHeight || child.scrolls() ||
                measurable.minIntrinsicHeight(constraints.maxWidth) <= constraints.maxHeight
            fitsWidth && fitsHeight
        }
        val index = children.indices.firstOrNull { fits(children[it], measurables[it]) } ?: children.lastIndex
        val placeables = measurables.map { it.measure(constraints.copy(minWidth = 0, minHeight = 0)) }
        val shown = placeables.getOrNull(index)
        val options = children.getOrNull(index)?.horizontalOptions()
        val spansWidth = options != null && childParent == LayoutParent.COLUMN && constraints.hasBoundedWidth
        val width = if (spansWidth) constraints.maxWidth else constraints.constrainWidth(shown?.width ?: 0)
        val height = constraints.constrainHeight(shown?.height ?: 0)
        layout(width, height) {
            shown?.place(options.horizontal().align(shown.width, width, layoutDirection), (height - shown.height) / 2)
            // As if it were shown: this view would then be as large as that child, and grow from where its own options put it.
            placeables.filter { it !== shown }.forEach { placeable ->
                val left = node.horizontalOptions().horizontal().align(placeable.width, width, layoutDirection)
                placeable.place(BESIDE_SCREEN + left, node.verticalOptions().vertical().align(placeable.height, height))
            }
        }
    }
}
