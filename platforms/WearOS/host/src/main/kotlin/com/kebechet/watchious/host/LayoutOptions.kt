package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.calculateEndPadding
import androidx.compose.foundation.layout.calculateStartPadding
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.BiasAlignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.ScreenScaffoldDefaults

// What a control's HorizontalOptions and VerticalOptions (MAUI's LayoutOptions, see LayoutOptions.cs) place it in. A
// stack ignores its children's options along its own direction, as MAUI does.
internal enum class LayoutParent {
    // A VStack, ScrollView or DigitalCrownRotation: places a child by its HorizontalOptions, within its own width.
    COLUMN,

    // A List or a Section: the same, with a LabeledContent's texts in line with the ones in buttons and headers.
    LIST,

    // A Card: the same as a COLUMN, but what has no HorizontalOptions is at the start.
    CARD,

    // An HStack: places a child by its VerticalOptions, within the row's height.
    ROW,

    // A page without a List or ScrollView: places a child by both, each with VerticalOptions in an equal share of the height the others
    // leave.
    PAGE,

    // A ZStack: places a child by both, within its own size. A stack in it is only as wide as its content.
    OVERLAY,

    // A page that has nothing but this control, which fills it.
    SCREEN,
}

internal enum class LayoutOption { START, CENTER, END, FILL }

internal fun UiNode.horizontalOptions(): LayoutOption? = layoutOption("HorizontalOptions")

internal fun UiNode.verticalOptions(): LayoutOption? = layoutOption("VerticalOptions")

// Whether HorizontalOptions keep a control that stretches across the width (RenderNode's fillWidth) at its own width.
internal fun UiNode.keepsOwnWidth(): Boolean = attribute("HorizontalOptions") in KEEP_WIDTH_OPTIONS

private val KEEP_WIDTH_OPTIONS = setOf("Start", "Center", "End")

private fun UiNode.layoutOption(name: String): LayoutOption? = when (val options = attribute(name)) {
    null -> null
    "Start" -> LayoutOption.START
    "Center" -> LayoutOption.CENTER
    "End" -> LayoutOption.END
    "Fill" -> LayoutOption.FILL
    else -> {
        reportUnknownValue(options, name, type)
        null
    }
}

// What is shown on the screen's edges, invisible controls, a section's header or footer without content, a Virtualize without items, a
// SwipeView without a row and its actions, and a NativeView's parts draw nothing here, and must not take a place (or a stack's spacing) either.
internal fun UiNode.takesNoPlace(): Boolean = isScreenEdge() || isInvisible() || isSwipeItems() || type == "NativePart" || type.startsWith("Apple.")
    || ((isSectionPart() || type == "SwipeView") && children.all { it.takesNoPlace() })
    || (type == "Virtualize" && attribute("ItemIds") == null)

// A column's children, each within the column's own width as its HorizontalOptions say: Start, Center and End by
// alignment, Fill by stretching (RenderNode's fillWidth), so that no child widens the column beyond its widest child.
// Every child gets the same box, so a change of options keeps the control's state.
@Composable
internal fun ColumnScope.ColumnChildren(
    nodes: List<UiNode>,
    dispatch: EventDispatch,
    parent: LayoutParent = LayoutParent.COLUMN,
    spacing: Dp = 0.dp,
) {
    val default = if (parent == LayoutParent.CARD) LayoutOption.START else null
    val shown = rememberShownChildren(nodes.filterNot { it.takesNoPlace() })
    shown.forEachIndexed { index, child ->
        val node = child.node
        key(node.id) {
            Box(
                Modifier
                    .align((node.horizontalOptions() ?: default).horizontal())
                    .placeInColumn(child) { shown.gapsBefore(spacing.roundToPx())[index] }
                    .then(child.modifier())
                    .withinRoundScreen(node, parent),
            ) {
                RenderNode(node, dispatch, parent)
            }
        }
    }
}

@Composable
internal fun ColumnScope.ColumnTitleRow(row: ListItem?, dispatch: EventDispatch) {
    if (row != null) {
        key(row.node.id) {
            Box(Modifier.align(Alignment.CenterHorizontally).withinRoundScreen(row.node, LayoutParent.COLUMN)) {
                SectionHeader(row.node, isListTitle = true, dispatch)
            }
        }
    }
}

@Composable
internal fun ColumnScope.ColumnToolbarRow(row: ListItem?, padding: PaddingValues, dispatch: EventDispatch) {
    if (row != null) {
        key(row.node.id) {
            Box(Modifier.align(Alignment.CenterHorizontally).withinRoundScreen(row.node, LayoutParent.COLUMN)) {
                ToolbarRow(row.toolbarItems, dispatch, Modifier.padding(padding))
            }
        }
    }
}

// A List row: the whole width of the list, its control placed in it.
@Composable
internal fun ListRow(row: UiNode, isFirst: Boolean, dispatch: EventDispatch, modifier: Modifier) {
    Box(modifier.fillMaxWidth(), contentAlignment = alignment(row.horizontalOptions(), null)) {
        if (row.type == "SectionHeader") {
            SectionHeader(row, isListTitle = isFirst, dispatch)
        } else {
            RenderNode(row, dispatch, LayoutParent.LIST)
        }
    }
}

// A page without a List or ScrollView: its content in the middle of the screen, as on watchOS, unless its controls'
// options put it elsewhere. A control with VerticalOptions takes an equal share of the height the others leave, as a
// SwiftUI frame with an unlimited height does. The padding, which grows with the screen, is the one that Material gives content
// that scrolls; near the top and bottom of a round screen a row gets less than the whole width (withinRoundScreen).
@Composable
internal fun PageContent(page: UiNode, toolbar: Toolbar, pageHeight: PageHeight, dispatch: EventDispatch) {
    Column(
        Modifier.fillMaxSize().padding(pagePadding(toolbar)).layout { measurable, constraints ->
            pageHeight.available = constraints.maxHeight
            val placeable = measurable.measure(constraints)
            layout(placeable.width, placeable.height) { placeable.place(0, 0) }
        },
    ) {
        ColumnToolbarRow(toolbar.topRow, TOP_ROW_PADDING, dispatch)
        VStackLayout(page.children, spacing = 0.dp, dispatch, Modifier.weight(1f).fillMaxWidth(), LayoutParent.PAGE, pageHeight)
        ColumnToolbarRow(toolbar.bottomRow, BOTTOM_ROW_PADDING, dispatch)
    }
}

@Composable
internal fun pagePadding(toolbar: Toolbar): PaddingValues {
    val padding = ScreenScaffoldDefaults.contentPadding
    val direction = LocalLayoutDirection.current
    return PaddingValues(
        start = padding.calculateStartPadding(direction),
        top = maxOf(padding.calculateTopPadding(), bottomOfTime()),
        end = padding.calculateEndPadding(direction),
        // EdgesPage already keeps the space of the edge button free.
        bottom = if (toolbar.primary == null) padding.calculateBottomPadding() else 0.dp,
    )
}

internal fun LayoutOption?.horizontal(): Alignment.Horizontal = when (this) {
    LayoutOption.START -> Alignment.Start
    LayoutOption.END -> Alignment.End
    LayoutOption.CENTER, LayoutOption.FILL, null -> Alignment.CenterHorizontally
}

internal fun LayoutOption?.vertical(): Alignment.Vertical = when (this) {
    LayoutOption.START -> Alignment.Top
    LayoutOption.END -> Alignment.Bottom
    LayoutOption.CENTER, LayoutOption.FILL, null -> Alignment.CenterVertically
}

internal fun alignment(horizontal: LayoutOption?, vertical: LayoutOption?): Alignment =
    BiasAlignment(horizontal.bias(), vertical.bias())

private fun LayoutOption?.bias(): Float = when (this) {
    LayoutOption.START -> -1f
    LayoutOption.END -> 1f
    LayoutOption.CENTER, LayoutOption.FILL, null -> 0f
}
