package com.kebechet.watchious.host

import android.os.SystemClock
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.layout.layout
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.constrainWidth
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.offset
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.IconButtonDefaults
import androidx.wear.compose.material3.ListHeaderDefaults
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.TextDefaults
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt
import kotlin.math.sqrt

// Between a control and the edge of the screen, as Material's own controls keep it (PaddingDefaults.edgePadding).
private val EDGE_PADDING = 2.dp

// A Button, NavigationLink, Toggle, CheckBox, RadioButton, TextField, Editor, Card and the items of a toolbar are round at their corners, which so need less of the screen's width.
private val CONTROL_CORNER = 26.dp

// Nothing of a line of text is at its box's very corner.
private val TEXT_CORNER = 4.dp

private const val SETTLED_MILLIS = 500L
private const val MAX_UNSETTLED_CHANGES = 5

// What a round screen shows of a page: nearer to its top and bottom, less of the width. Rows there are kept to the width there
// is (withinRoundScreen). It spans the page, or all of what a ScrollView scrolls.
internal class RoundArea(private val diameter: Float, private val edgePadding: Float) {
    var coordinates: LayoutCoordinates? = null

    // The ones that come or go now, with which the rows beside them move.
    val moving = mutableSetOf<ShownChild>()

    // How much of the left and the right side of a column isn't on the screen where the row is; with scrolling, where it is once
    // the content is scrolled to the top or the bottom, as in between it can be anywhere.
    fun sidesOutside(row: LayoutCoordinates, column: LayoutCoordinates, corner: Float, space: InnerSpace): Sides {
        val area = coordinates?.takeIf { it.isAttached } ?: return Sides.None
        val top = area.localPositionOf(row, Offset.Zero).y
        val height = max(area.size.height.toFloat(), diameter)
        val below = height - top - row.size.height
        val distanceToEdge = min(top + space.top, below + space.bottom)
        val halfWidth = halfWidth(distanceToMiddle = diameter / 2 - distanceToEdge, min(corner, row.size.height / 2f))
        val columnLeft = area.localPositionOf(column, Offset.Zero).x
        // In a child that a ViewThatFits doesn't show now.
        val left = if (columnLeft >= BESIDE_SCREEN / 2) columnLeft - BESIDE_SCREEN else columnLeft
        return outside(left + space.side, left + column.size.width - space.side, halfWidth)
    }

    // The same for a full-width row of a List, whose first row is this far from the top edge, or last row from the bottom edge.
    fun sidesOutside(distanceToEdge: Float, padding: Float, corner: Float): Sides =
        outside(padding, diameter - padding, halfWidth(distanceToMiddle = diameter / 2 - distanceToEdge, corner))

    private fun outside(left: Float, right: Float, halfWidth: Float): Sides = Sides(
        left = max(0f, diameter / 2 - halfWidth - left).roundToInt(),
        right = max(0f, right - diameter / 2 - halfWidth).roundToInt(),
    )

    // Half the width of the widest box with these corners whose farther edge is this far from the screen's middle.
    private fun halfWidth(distanceToMiddle: Float, corner: Float): Float {
        // No farther out than the page's own padding (ScreenScaffoldDefaults.contentPadding): content that needs more height
        // than there is would only need more of it in a narrower column.
        val cornerDistance = min(distanceToMiddle, diameter * 0.4f) - corner
        val radius = diameter / 2 - edgePadding - corner
        return if (cornerDistance <= 0) diameter / 2 else corner + sqrt(radius * radius - cornerDistance * cornerDistance)
    }
}

// The space in a control around its text, which may be off the screen.
internal class InnerSpace(val side: Float, val top: Float, val bottom: Float)

internal data class Sides(val left: Int, val right: Int) {
    fun atMost(width: Int): Sides {
        val sum = left + right
        if (sum <= width) {
            return this
        }
        val newLeft = left * width.coerceAtLeast(0) / sum
        return Sides(newLeft, width.coerceAtLeast(0) - newLeft)
    }

    companion object {
        val None = Sides(0, 0)
    }
}

internal val LocalRoundArea = compositionLocalOf<RoundArea?> { null }

// Null on a square screen.
@Composable
internal fun rememberRoundArea(): RoundArea? {
    val configuration = LocalConfiguration.current
    val density = LocalDensity.current
    return remember(configuration.isScreenRound, configuration.screenWidthDp, density) {
        if (configuration.isScreenRound) with(density) { RoundArea(configuration.screenWidthDp.dp.toPx(), EDGE_PADDING.toPx()) } else null
    }
}

@Composable
internal fun RoundScreen(content: @Composable () -> Unit) {
    val area = rememberRoundArea()
    Box(Modifier.fillMaxSize().roundArea(area)) {
        CompositionLocalProvider(LocalRoundArea provides area, content = content)
    }
}

internal fun Modifier.roundArea(area: RoundArea?): Modifier =
    if (area == null) this else onGloballyPositioned { area.coordinates = it }

// For the first and the last row of a List, which are at rest these distances from the screen's edges.
@Composable
internal fun RoundArea.edgeRowSides(row: UiNode, top: Dp?, bottom: Dp?, padding: Dp): Sides = with(LocalDensity.current) {
    val space = row.innerSpace(this, LayoutParent.LIST)
    val distance = listOfNotNull(top?.let { it.toPx() + space.top }, bottom?.let { it.toPx() + space.bottom }).min()
    sidesOutside(distance, padding.toPx() + space.side, row.corner().toPx())
}

// For a row of a column: gives it the width that the round screen has at the row's height. Where the row is shows only once it
// is laid out, so a row that is too wide is laid out again in the next frame.
@Composable
internal fun Modifier.withinRoundScreen(node: UiNode, parent: LayoutParent): Modifier {
    val area = LocalRoundArea.current
    if (area == null || node.isColumn()) {
        return this
    }
    val density = LocalDensity.current
    val corner = with(density) { node.corner().toPx() }
    val space = node.innerSpace(density, parent)
    val fit = remember(area) { RoundFit() }
    return onGloballyPositioned { row ->
        val column = row.parentLayoutCoordinates
        if (column != null) {
            fit.change(area.sidesOutside(row, column, corner, space), isMoving = area.moving.any { it.isMoving })
        }
    }.insideOf(node) { fit.sides }
}

// The distance that Material keeps between a list's first or last item and the screen's edge, by what the item is, as a wide
// item needs more of it on a round screen.
@Composable
internal fun UiNode.minimumTopPadding(): Dp {
    val padding = when (type) {
        "Label", "LabeledContent", "SectionFooter", UiNode.TEXT_TYPE -> TextDefaults.minimumTopListContentPadding
        "SectionHeader" -> ListHeaderDefaults.minimumTopListContentPadding
        else -> minimumPadding()
    }
    return maxOf(padding, bottomOfTime())
}

internal val LocalIsTimeHidden = compositionLocalOf { false }

// Material's paddings don't grow with the user's text size, and the time does.
@Composable
internal fun bottomOfTime(): Dp =
    if (LocalIsTimeHidden.current) 0.dp else EDGE_PADDING + with(LocalDensity.current) { MaterialTheme.typography.arcMedium.fontSize.toDp() }

@Composable
internal fun UiNode.minimumBottomPadding(): Dp = when (type) {
    "Label", "LabeledContent", "SectionFooter", UiNode.TEXT_TYPE -> TextDefaults.minimumBottomListContentPadding
    "SectionHeader" -> ListHeaderDefaults.minimumBottomListContentPadding
    else -> minimumPadding()
}

@Composable
private fun UiNode.minimumPadding(): Dp = when (type) {
    "Image", "ProgressView", "Gauge", "IconButton", "Shape", "GraphicsView", "Chart", TOOLBAR_ROW_TYPE -> IconButtonDefaults.minimumVerticalListContentPadding
    else -> ButtonDefaults.minimumVerticalListContentPadding
}

// The control that a column starts or ends with, which may be in a stack of its own.
internal fun UiNode.edgeRow(select: (List<UiNode>) -> UiNode?): UiNode? {
    val row = select(children.filterNot { it.takesNoPlace() }) ?: return null
    return if (row.isColumn()) row.edgeRow(select) ?: row else row
}

internal fun UiNode.corner(): Dp = when (if (isPickerRow()) "Button" else type) {
    "Button", "IconButton", "NavigationLink", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "Card", "Slider", "Stepper",
    TOOLBAR_ROW_TYPE -> CONTROL_CORNER
    "HorizontalScrollView" -> children.firstOrNull { !it.takesNoPlace() }?.corner() ?: TEXT_CORNER
    else -> TEXT_CORNER
}

private fun UiNode.innerSpace(density: Density, parent: LayoutParent): InnerSpace = with(density) {
    when {
        // ListHeaderDefaults.SubHeaderContentPadding
        type == "SectionHeader" -> InnerSpace(ROW_PADDING.toPx(), 16.dp.toPx(), 8.dp.toPx())
        type == "SectionFooter" -> InnerSpace(ROW_PADDING.toPx(), FOOTER_TOP_PADDING.toPx(), FOOTER_BOTTOM_PADDING.toPx())
        type == "LabeledContent" && parent == LayoutParent.LIST -> InnerSpace(ROW_PADDING.toPx(), LABELED_ROW_PADDING.toPx(), LABELED_ROW_PADDING.toPx())
        else -> InnerSpace(0f, 0f, 0f)
    }
}

// Not much narrower than its longest word, with which its text would get too small (WatchText): a corner that is a little off the screen reads
// better.
internal fun Modifier.insideOf(row: UiNode, sides: () -> Sides): Modifier = layout { measurable, constraints ->
    val wanted = sides()
    val (left, right) = if (wanted == Sides.None || row.takesAnyWidth() || row.isPictureAcrossWidth()) {
        wanted
    } else {
        wanted.atMost(constraints.maxWidth - (measurable.minIntrinsicWidth(constraints.maxHeight) * row.leastShareOfWidth()).roundToInt())
    }
    val placeable = measurable.measure(constraints.offset(horizontal = -left - right))
    val width = constraints.constrainWidth(placeable.width + left + right)
    layout(width, placeable.height) { placeable.place(left, 0) }
}

private fun UiNode.leastShareOfWidth(): Float = when (if (isPickerRow()) "Button" else type) {
    "Label", "LabeledContent", "SectionHeader", "SectionFooter", "Button", "NavigationLink", "Toggle", "CheckBox", "RadioButton", "Card" -> 0.7f
    else -> 1f
}

// Its own rows are kept to the screen's width.
private fun UiNode.isColumn(): Boolean = type in COLUMN_TYPES

// Whether a row in it has nothing beside it.
internal fun UiNode.spansScreen(): Boolean = isColumn() || type == "List" || type == "ScrollView"

private val COLUMN_TYPES = setOf("VStack", "DigitalCrownRotation", "Section", "ViewThatFits", "Virtualize", "VirtualizeItem", "SwipeView")

private class RoundFit {
    var sides by mutableStateOf(Sides.None)
        private set
    private var hasPlace = false
    private var changes = 0
    private var changedAt = 0L

    // A narrower text gets higher and moves the other rows, which may then get another width and move this one. So that they
    // can't push each other back and forth forever, a row that keeps changing only gets narrower.
    fun change(newSides: Sides, isMoving: Boolean) {
        // A row that moves gets the width of its last place, instead of another one at each step.
        if (newSides == sides || (isMoving && hasPlace)) {
            return
        }
        hasPlace = true
        val now = SystemClock.uptimeMillis()
        if (now - changedAt > SETTLED_MILLIS) {
            changes = 0
        }
        val isNarrower = newSides.left >= sides.left && newSides.right >= sides.right
        if (isNarrower || changes < MAX_UNSETTLED_CHANGES) {
            sides = newSides
            changes++
            changedAt = now
        }
    }
}
