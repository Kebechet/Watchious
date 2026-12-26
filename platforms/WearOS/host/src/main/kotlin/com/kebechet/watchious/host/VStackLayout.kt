package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.layout.Measurable
import androidx.compose.ui.layout.Placeable
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.constrainWidth
import androidx.compose.ui.unit.dp
import kotlin.math.roundToInt

// A VStack, or a page that doesn't scroll. A Spacer takes the height that is free, as Modifier.weight does in Compose's Column, which
// would leave it none at all, not even its MinLength, where the height has no end. pageHeight hears when that of the page isn't enough.
@Composable
internal fun VStackLayout(
    nodes: List<UiNode>,
    spacing: Dp,
    dispatch: EventDispatch,
    modifier: Modifier,
    parent: LayoutParent = LayoutParent.COLUMN,
    pageHeight: PageHeight? = null,
) {
    val shown = rememberShownChildren(nodes.filterNot { it.takesNoPlace() })
    val children = shown.map { it.node }
    Layout(
        content = {
            shown.forEach { child ->
                key(child.node.id) {
                    Box(child.modifier().withinRoundScreen(child.node, parent)) { RenderNode(child.node, dispatch, parent) }
                }
            }
        },
        modifier = modifier,
    ) { measurables, constraints ->
        val gaps = shown.gapsBefore(spacing.roundToPx())
        val allGaps = gaps.sum()
        val space = Constraints(maxWidth = constraints.maxWidth, maxHeight = constraints.maxHeight)
        val placeables = arrayOfNulls<Placeable>(measurables.size)
        val heights = IntArray(measurables.size)
        val takesRest = children.map { constraints.hasBoundedHeight && it.takesFreeHeight(parent) }
        var isTooSmall = false

        var left = constraints.maxHeight
        // One that depends on the height it gets comes after the ones that don't.
        children.indices.filterNot { takesRest[it] }.sortedBy { children[it].adaptsToHeight() }.forEachIndexed { position, index ->
            // In content that is too high the gaps of the later ones don't count, as in a Column.
            val gapsBefore = if (children[index].adaptsToHeight()) allGaps else gaps.take(position + 1).sum()
            val rest = if (constraints.hasBoundedHeight) space.copy(maxHeight = (left - gapsBefore).coerceAtLeast(0)) else space
            if (pageHeight != null && rest.hasBoundedHeight) {
                // Compose lays out a child again that is asked after it was measured, so this one would be again and again.
                isTooSmall = isTooSmall || measurables[index].leastHeight(children[index], rest.maxWidth, density = this) > rest.maxHeight
            }
            val placeable = measurables[index].measure(rest)
            placeables[index] = placeable
            heights[index] = (placeable.height * shown[index].share).roundToInt()
            left -= heights[index]
        }
        val takingRest = children.indices.filter { takesRest[it] }
        val least = takingRest.map { if (children[it].scrolls()) 0 else measurables[it].minIntrinsicHeight(constraints.maxWidth) }
        shareRest(least, left - allGaps).forEachIndexed { position, height ->
            val index = takingRest[position]
            val isSpacer = children[index].type == "Spacer"
            placeables[index] = measurables[index].measure(space.copy(minHeight = if (isSpacer) height else 0, maxHeight = height))
            heights[index] = height
        }

        val width = constraints.constrainWidth(placeables.maxOfOrNull { it?.width ?: 0 } ?: 0)
        val contentHeight = heights.sum() + allGaps
        if (pageHeight != null && constraints.hasBoundedHeight && (isTooSmall || contentHeight > constraints.maxHeight)) {
            pageHeight.needsMore()
        }
        val height = constraints.constrainHeight(contentHeight)
        layout(width, height) {
            var y = ((height - contentHeight).coerceAtLeast(0) / 2f).roundToInt()
            placeables.forEachIndexed { index, placeable ->
                y += gaps[index]
                if (placeable != null) {
                    val x = children[index].horizontalOptions().horizontal().align(placeable.width, width, layoutDirection)
                    // Its top stays where it is while it comes or goes.
                    val space = maxOf(heights[index], placeable.height)
                    placeable.place(x, y + children[index].verticalOptions().vertical().align(placeable.height, space))
                }
                y += heights[index]
            }
        }
    }
}

// A picture gets smaller instead, and so does a NativeView, which Compose can't always ask how high it wants to be.
private fun Measurable.leastHeight(child: UiNode, width: Int, density: Density): Int =
    if (child.hasPicture()) with(density) { SMALLEST_PICTURE.roundToPx() } else minIntrinsicHeight(width)

private val SMALLEST_PICTURE = 48.dp

// Each gets an equal share of what is left, unless it needs more.
internal fun shareRest(least: List<Int>, left: Int): List<Int> {
    val shares = least.toMutableList()
    var rest = left
    least.indices.sortedBy { least[it] }.reversed().forEachIndexed { position, index ->
        shares[index] = maxOf(least[index], rest / (least.size - position))
        rest -= shares[index]
    }
    return shares
}

private fun UiNode.takesFreeHeight(parent: LayoutParent): Boolean =
    type == "Spacer" || fillsHeight() || (parent == LayoutParent.PAGE && attributes["VerticalOptions"] != null)

// Whether a Spacer in it makes it as high as it can be.
internal fun UiNode.fillsHeight(): Boolean = !takesNoPlace() && attributes["HeightRequest"] == null && when (type) {
    "VStack", "DigitalCrownRotation" -> children.any { it.type == "Spacer" || it.fillsHeight() }
    "HStack", "ZStack", "ViewThatFits" -> children.any { it.fillsHeight() }
    else -> false
}

// In a Grid, a List and a ScrollView the height has no end.
private fun UiNode.adaptsToHeight(): Boolean =
    type == "ViewThatFits" || isPicture() || (type != "Grid" && !fillsPage() && children.any { it.adaptsToHeight() })

private fun UiNode.hasPicture(): Boolean = isPicture() || children.any { it.hasPicture() }

// Without a height of its own it is as large as there is space for.
internal fun UiNode.isPicture(): Boolean = (type == "Image" || type == "NativeView") && attributes["HeightRequest"] == null

internal fun UiNode.scrolls(): Boolean = !takesNoPlace() && (fillsPage() || children.any { it.scrolls() })
