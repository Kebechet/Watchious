package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.BiasAlignment
import androidx.compose.ui.Modifier
import androidx.wear.compose.material3.ScreenScaffoldDefaults

// What a control's HorizontalOptions and VerticalOptions (MAUI's LayoutOptions, see LayoutOptions.cs) place it in. A
// stack ignores its children's options along its own direction, as MAUI does.
internal enum class LayoutParent {
    // A VStack, ScrollView or DigitalCrownRotation: places a child by its HorizontalOptions, within its own width.
    COLUMN,

    // A List or a Section: the same, with a LabeledContent's texts in line with the ones in buttons and headers.
    LIST,

    // An HStack: places a child by its VerticalOptions, within the row's height.
    ROW,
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

// Blank text between the markup's tags, the other platform's controls, the ones on the screen's edges, invisible ones and a section's
// header or footer without content draw nothing here, and must not take a place (or a stack's spacing) either.
internal fun UiNode.takesNoPlace(): Boolean =
    isBlankText() || isAppleOnly() || isScreenEdge() || isInvisible() || (isSectionPart() && children.all { it.takesNoPlace() })

// A column's children, each within the column's own width as its HorizontalOptions say: Start, Center and End by
// alignment, Fill by stretching (RenderNode's fillWidth), so that no child widens the column beyond its widest child.
// Every child gets the same box, so a change of options keeps the control's state.
@Composable
internal fun ColumnScope.ColumnChildren(nodes: List<UiNode>, dispatch: EventDispatch, parent: LayoutParent = LayoutParent.COLUMN) {
    nodes.filterNot { it.takesNoPlace() }.forEach { node ->
        key(node.id) {
            Box(Modifier.align(node.horizontalOptions().horizontal()).withinRoundScreen(node, parent)) {
                RenderNode(node, dispatch, parent)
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
internal fun PageContent(page: UiNode, dispatch: EventDispatch) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(ScreenScaffoldDefaults.contentPadding),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        page.children.filterNot { it.takesNoPlace() }.forEach { child ->
            key(child.id) {
                val vertical = child.verticalOptions()
                Box(
                    modifier = (if (vertical != null) Modifier.weight(1f) else Modifier).fillMaxWidth(),
                    contentAlignment = alignment(child.horizontalOptions(), vertical),
                ) {
                    Box(Modifier.withinRoundScreen(child, LayoutParent.COLUMN)) {
                        RenderNode(child, dispatch, LayoutParent.COLUMN)
                    }
                }
            }
        }
    }
}

private fun LayoutOption?.horizontal(): Alignment.Horizontal = when (this) {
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
