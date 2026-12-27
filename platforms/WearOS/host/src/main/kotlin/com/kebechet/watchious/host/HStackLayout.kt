package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.constrainWidth
import kotlin.math.roundToInt

// An HStack, whose children share its width as SwiftUI's do. Compose's Row gives each child all that is left, so a long text
// would leave the next child no width at all, and that child, wrapped after every letter, the controls below it no height
// (https://github.com/Kebechet/Watchious/issues/229).
@Composable
internal fun HStackLayout(node: UiNode, spacing: Dp, dispatch: EventDispatch, modifier: Modifier = Modifier) {
    val shown = rememberShownChildren(node.children.filterNot { it.takesNoPlace() })
    val children = shown.map { it.node }
    val scrolledWidth = LocalScrolledWidth.current
    Layout(
        content = {
            shown.forEach { child -> key(child.node.id) { Box(child.modifier()) { RenderNode(child.node, dispatch, LayoutParent.ROW) } } }
        },
        modifier = modifier,
    ) { measurables, constraints ->
        val gapsBefore = shown.gapsBefore(spacing.roundToPx())
        val gaps = gapsBefore.sum()
        val (spacers, others) = children.indices.partition { children[it].type == "Spacer" }
        val leastSpaces = spacers.map { measurables[it].minIntrinsicWidth(constraints.maxHeight) }
        val wanted = others.map { if (children[it].takesAnyWidth()) Constraints.Infinity else measurables[it].maxIntrinsicWidth(constraints.maxHeight) }
        val widths = if (constraints.hasBoundedWidth) {
            // A Spacer takes what the others leave, so none of them stretches.
            val stretches = others.map { spacers.isEmpty() && children[it].stretchesInRow() }
            shareWidth(wanted, stretches, (constraints.maxWidth - gaps - leastSpaces.sum()).coerceAtLeast(0))
        } else {
            // In a horizontal ScrollView, whose limit a row in it hands on to its own children.
            val widest = scrolledWidth?.value ?: Constraints.Infinity
            others.zip(wanted) { index, width -> if (width != Constraints.Infinity && children[index].type in ROWS) Constraints.Infinity else minOf(width, widest) }
        }
        val placed = others.zip(widths).associate { (index, width) ->
            index to measurables[index].measure(Constraints(maxWidth = width, maxHeight = constraints.maxHeight))
        }
        val spaces = if (constraints.hasBoundedWidth) shareRest(leastSpaces, constraints.maxWidth - gaps - placed.values.sumOf { it.width }) else leastSpaces
        val placedSpacers = spacers.zip(spaces).associate { (index, width) -> index to measurables[index].measure(Constraints.fixedWidth(width)) }
        val placeables = children.indices.map { placed[it] ?: placedSpacers.getValue(it) }
        val placeWidths = placeables.mapIndexed { index, placeable -> (placeable.width * shown[index].share).roundToInt() }
        val contentWidth = placeWidths.sum() + gaps
        val width = constraints.constrainWidth(contentWidth)
        val height = constraints.constrainHeight(placeables.maxOfOrNull { it.height } ?: 0)
        layout(width, height) {
            var x = (width - contentWidth).coerceAtLeast(0) / 2
            placeables.forEachIndexed { index, placeable ->
                x += gapsBefore[index]
                // Fill centers it too: no control stretches vertically.
                placeable.placeRelative(x, children[index].verticalOptions().vertical().align(placeable.height, height))
                x += placeWidths[index]
            }
        }
    }
}

// How wide each child of an HStack may be. Each gets what it wants as long as that is at most an equal share of what the ones that
// want less leave. What is then still free goes to the children that stretch, which end up equally wide if they can.
internal fun shareWidth(wanted: List<Int>, stretches: List<Boolean>, available: Int): List<Int> {
    val widths = wanted.toMutableList()
    var left = available
    val fromNarrowest = wanted.indices.sortedBy { wanted[it] }
    fromNarrowest.forEachIndexed { position, index ->
        widths[index] = minOf(wanted[index], left / (wanted.size - position))
        left -= widths[index]
    }

    val stretching = wanted.indices.filter { stretches[it] }
    shareRest(stretching.map { widths[it] }, left + stretching.sumOf { widths[it] }).forEachIndexed { position, width ->
        widths[stretching[position]] = width
    }
    return widths
}

// Its own children stretch across the width it gets.
private fun UiNode.stretchesInRow(): Boolean = type in STRETCHING_IN_ROW && !hasOwnWidth()

private val STRETCHING_IN_ROW = setOf("VStack", "ZStack", "DigitalCrownRotation", "Section", "LabeledContent", "NavigationLink", "Card")

private val ROWS = setOf("HStack", "Grid")

// Compose can't tell how wide a List or ScrollView wants to be, and for a text field or a bar it says how wide their text is. What a
// NativeView draws may have no width of its own, such as a chart.
internal fun UiNode.takesAnyWidth(): Boolean = !hasOwnWidth() && !takesNoPlace() && (
    fillsPage() || type == "HorizontalScrollView" || type == "PickerGroup" || type == "TextField" || type == "Editor" || type == "Slider" || type == "Stepper" || type == "Chart" || type == "NativeView" || (type == "ProgressView" && attributes["Style"] == "Linear") || isBarGauge() ||
        isGridAcrossWidth() || (type == "HStack" && children.any { it.type == "Spacer" }) || children.any { it.takesAnyWidth() })

private fun UiNode.hasOwnWidth(): Boolean = attributes["WidthRequest"] != null
