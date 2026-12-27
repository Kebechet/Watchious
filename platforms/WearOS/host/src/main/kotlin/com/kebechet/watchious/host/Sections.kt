package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowRight
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.painter.BrushPainter
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.Button
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.Icon
import androidx.wear.compose.material3.ListHeader
import androidx.wear.compose.material3.ListSubHeader
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.LocalTextConfiguration
import androidx.wear.compose.material3.LocalTextStyle
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.TextConfiguration

// The space beside a text that lines it up with the ones in Material's buttons and list headers.
internal val ROW_PADDING = 14.dp
internal val LABELED_ROW_PADDING = 4.dp
internal val FOOTER_TOP_PADDING = 4.dp
internal val FOOTER_BOTTOM_PADDING = 8.dp

private val PART_SPACING = 6.dp
private val VALUE_SPACING = 8.dp
private val CHEVRON_SIZE = 20.dp

// Of a value and a chevron, on a Background whose text color is for all of a control's texts.
private const val SECONDARY_ALPHA = 0.7f

// Whether a control is in a section's header or footer, whose text style a Label without a Style has.
internal val LocalIsInSectionPart = compositionLocalOf { false }

// toolbarItems: of a row with items of the page's toolbar, which has a node only for its place in the list. virtualRows: all the rows of a
// Virtualize. swipeView: around the row's control, when a swipe shows actions.
internal class ListItem(
    val node: UiNode,
    val isEnabled: Boolean,
    val toolbarItems: List<ToolbarItem> = emptyList(),
    val virtualRows: VirtualRows? = null,
    val swipeView: UiNode? = null,
) {
    val count: Int get() = virtualRows?.count ?: 1

    fun key(index: Int): Any = virtualRows?.key(index) ?: (swipeView ?: node).id

    fun row(index: Int): ListItem = virtualRows?.row(index) ?: this
}

// What a List shows, one after the other: its rows, and the header, rows and footer of its sections (Section.cs).
internal fun UiNode.listItems(isEnabled: Boolean = true): List<ListItem> = children.filterNot { it.takesNoPlace() || it.type == "Spacer" }.flatMap { child ->
    when (child.type) {
        "Section" -> child.listItems(isEnabled && child.attribute("IsEnabled") != "false")
        "Virtualize" -> listOf(ListItem(child, isEnabled, virtualRows = VirtualRows(child, isEnabled)))
        else -> listOf(child.rowItem(isEnabled))
    }
}

internal fun UiNode.rowItem(isEnabled: Boolean): ListItem = if (type == "SwipeView") ListItem(onlyControl(), isEnabled, swipeView = this) else ListItem(this, isEnabled)

// Of a SwipeView or of an item of a Virtualize. One control is the row itself, with its place and its background. Several are a stack.
internal fun UiNode.onlyControl(): UiNode = children.filterNot { it.takesNoPlace() }.singleOrNull() ?: this

internal fun UiNode.isSectionPart(): Boolean = type == "SectionHeader" || type == "SectionFooter"

// Material has a header for the title of a list, in the middle, and a smaller one for the groups in it.
@Composable
internal fun SectionHeader(node: UiNode, isListTitle: Boolean, dispatch: EventDispatch) {
    val content: @Composable RowScope.() -> Unit = { SectionPartContent(node, dispatch) }
    if (isListTitle) ListHeader(content = content) else ListSubHeader(label = content)
}

@Composable
internal fun SectionFooter(node: UiNode, dispatch: EventDispatch) {
    CompositionLocalProvider(
        LocalContentColor provides MaterialTheme.colorScheme.onSurfaceVariant,
        LocalTextStyle provides MaterialTheme.typography.bodySmall,
        LocalTextConfiguration provides TextConfiguration(startOfLayout, LocalTextConfiguration.current.overflow, Int.MAX_VALUE),
    ) {
        Row(Modifier.fillMaxWidth().padding(start = ROW_PADDING, top = FOOTER_TOP_PADDING, end = ROW_PADDING, bottom = FOOTER_BOTTOM_PADDING)) {
            SectionPartContent(node, dispatch)
        }
    }
}

@Composable
private fun SectionPartContent(node: UiNode, dispatch: EventDispatch) {
    CompositionLocalProvider(LocalIsInSectionPart provides true) {
        HStackLayout(node, PART_SPACING, dispatch)
    }
}

@Composable
internal fun WatchLabeledContent(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val textColor = node.textColor()
    val style = MaterialTheme.typography.bodyMedium
    LabeledRow(
        // TalkBack reads both as one.
        modifier = modifier.semantics(mergeDescendants = true) {},
        valueTakesAnyWidth = node.takesAnyWidth(),
        label = { WatchText(node.attribute("Text").orEmpty(), color = textColor ?: Color.Unspecified, style = style, textAlign = startOfLayout) },
        value = { isBelow ->
            CompositionLocalProvider(
                LocalContentColor provides (textColor?.copy(alpha = SECONDARY_ALPHA) ?: MaterialTheme.colorScheme.onSurfaceVariant),
                LocalTextStyle provides style,
            ) {
                val value = node.attribute("Value")
                if (value != null) {
                    WatchText(value, textAlign = if (isBelow) startOfLayout else endOfLayout)
                } else {
                    HStackLayout(node, PART_SPACING, dispatch)
                }
            }
        },
    )
}

// The label at the start and the value at the end of the width, which they share like the children of an HStack when both are long. Where one
// of their words is wider than its share, the value is below the label.
@Composable
private fun LabeledRow(modifier: Modifier, valueTakesAnyWidth: Boolean, label: @Composable () -> Unit, value: @Composable (isBelow: Boolean) -> Unit) {
    var isBelow by remember { mutableStateOf(false) }
    Layout(contents = listOf(label, { value(isBelow) }), modifier = modifier) { (labels, values), constraints ->
        val gap = VALUE_SPACING.roundToPx()
        val wanted = listOf(
            labels.first().maxIntrinsicWidth(constraints.maxHeight),
            if (valueTakesAnyWidth) Constraints.Infinity else values.first().maxIntrinsicWidth(constraints.maxHeight),
        )
        val widths = if (constraints.hasBoundedWidth) {
            shareWidth(wanted, listOf(false, false), (constraints.maxWidth - gap).coerceAtLeast(0))
        } else {
            wanted
        }
        val longestWords = listOf(
            labels.first().minIntrinsicWidth(constraints.maxHeight),
            if (valueTakesAnyWidth) 0 else values.first().minIntrinsicWidth(constraints.maxHeight),
        )
        if (longestWords.zip(widths).any { (word, width) -> word > width }) {
            isBelow = true
            val space = Constraints(maxWidth = constraints.maxWidth, maxHeight = constraints.maxHeight)
            val top = labels.first().measure(space)
            val bottom = values.first().measure(space)
            val width = maxOf(top.width, bottom.width).coerceIn(constraints.minWidth, constraints.maxWidth)
            val height = (top.height + bottom.height).coerceIn(constraints.minHeight, constraints.maxHeight)
            return@Layout layout(width, height) {
                top.placeRelative(0, 0)
                bottom.placeRelative(0, top.height)
            }
        }
        isBelow = false
        val (start, end) = listOf(labels.first(), values.first()).mapIndexed { index, measurable ->
            measurable.measure(Constraints(maxWidth = widths[index], maxHeight = constraints.maxHeight))
        }
        val width = (start.width + gap + end.width).coerceIn(constraints.minWidth, constraints.maxWidth)
        val height = maxOf(start.height, end.height).coerceIn(constraints.minHeight, constraints.maxHeight)
        layout(width, height) {
            start.placeRelative(0, (height - start.height) / 2)
            end.placeRelative(width - end.width, (height - end.height) / 2)
        }
    }
}

// Material's button for a list, with the value below the text and a chevron at its end.
@Composable
internal fun WatchNavigationLink(node: UiNode, dispatch: EventDispatch, modifier: Modifier, spansWidth: Boolean) {
    val onClick = { node.dispatch("click", null, dispatch) }
    val isEnabled = LocalIsEnabled.current
    val background = node.background()
    val textColor = node.textColor() ?: Color.Unspecified
    val colors = if (background != null) {
        ButtonDefaults.buttonWithContainerPainterColors(contentColor = textColor, secondaryContentColor = textColor.secondary())
    } else {
        ButtonDefaults.filledTonalButtonColors(contentColor = textColor)
    }
    val secondaryColor = if (isEnabled) colors.secondaryContentColor else colors.disabledSecondaryContentColor
    val content: @Composable RowScope.() -> Unit = {
        Row(
            modifier = if (spansWidth) Modifier.fillMaxWidth() else Modifier,
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f, fill = false).silentIfSpoken(node)) {
                WatchText(
                    text = node.attribute("Text").orEmpty(),
                    style = node.textStyle(LocalTextStyle.current),
                    textAlign = startOfLayout,
                    maxLines = node.maxLines() ?: 3,
                    overflow = node.textOverflow(),
                    canBeCut = node.maxLines() != null,
                )
                val value = node.attribute("Value")
                if (!value.isNullOrEmpty()) {
                    WatchText(value, color = secondaryColor, style = MaterialTheme.typography.labelSmall, textAlign = startOfLayout, maxLines = 2)
                }
            }
            Icon(
                Icons.AutoMirrored.Rounded.KeyboardArrowRight,
                contentDescription = null,
                modifier = Modifier.padding(start = 4.dp).size(CHEVRON_SIZE),
                tint = secondaryColor,
            )
        }
    }
    if (background == null) {
        Button(onClick = onClick, modifier = modifier, enabled = isEnabled, colors = colors, border = ambientBorder(isEnabled), content = content)
    } else {
        Button(
            onClick = onClick,
            containerPainter = remember(background) { BrushPainter(background) },
            modifier = modifier,
            enabled = isEnabled,
            colors = colors,
            content = content,
        )
    }
}

internal fun Color.secondary(): Color = if (this == Color.Unspecified) this else copy(alpha = SECONDARY_ALPHA)
