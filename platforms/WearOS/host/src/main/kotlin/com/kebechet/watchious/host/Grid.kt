package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.runtime.Composable
import androidx.compose.runtime.State
import androidx.compose.runtime.key
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.IntrinsicMeasurable
import androidx.compose.ui.layout.IntrinsicMeasureScope
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.layout.Measurable
import androidx.compose.ui.layout.MeasurePolicy
import androidx.compose.ui.layout.MeasureResult
import androidx.compose.ui.layout.MeasureScope
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.constrainWidth
import androidx.compose.ui.unit.dp
import kotlin.math.roundToInt

// A column of a Grid (Grid.cs): Auto has neither a width nor a share.
internal class GridColumn(val width: Dp? = null, val share: Float? = null)

// column: null for a child of the Grid that isn't in a GridRow, which spans them all.
private class GridCell(val node: UiNode, val row: Int, val column: Int?)

@Composable
internal fun WatchGrid(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val rows = rememberShownChildren(node.children.filterNot { it.takesNoPlace() || (it.type == "GridRow" && it.cells().isEmpty()) })
    val cells = rows.flatMapIndexed { row, child ->
        val isRow = child.node.type == "GridRow"
        child.gridCells().mapIndexed { column, cell -> GridCell(cell, row, if (isRow) column else null) }
    }
    Layout(
        content = {
            rows.forEach { row ->
                key(row.node.id) {
                    row.Move()
                    row.gridCells().forEach { cell ->
                        key(cell.id) { Box(row.modifier(cell)) { RenderNode(cell, dispatch, LayoutParent.COLUMN) } }
                    }
                }
            }
        },
        modifier = modifier,
        measurePolicy = GridMeasurePolicy(
            rows,
            cells,
            node.gridColumns(),
            fillsWidth = !node.keepsOwnWidth() || node.attributes["WidthRequest"] != null,
            columnSpacing = node.dimension("ColumnSpacing") ?: DEFAULT_SPACING.dp,
            rowSpacing = node.dimension("RowSpacing") ?: DEFAULT_SPACING.dp,
            LocalScrolledWidth.current,
        ),
    )
}

private class GridMeasurePolicy(
    private val rows: List<ShownChild>,
    private val cells: List<GridCell>,
    definedColumns: List<GridColumn>,
    private val fillsWidth: Boolean,
    private val columnSpacing: Dp,
    private val rowSpacing: Dp,
    private val scrolledWidth: State<Int>?,
) : MeasurePolicy {
    private val columnCount = maxOf(definedColumns.size, cells.maxOfOrNull { (it.column ?: -1) + 1 } ?: 0)
    private val columns = List(columnCount) { definedColumns.getOrNull(it) ?: GridColumn() }

    override fun MeasureScope.measure(measurables: List<Measurable>, constraints: Constraints): MeasureResult {
        val columnGap = columnSpacing.roundToPx()
        val rowGaps = rows.gapsBefore(rowSpacing.roundToPx())
        val gaps = columnGap * (columnCount - 1).coerceAtLeast(0)
        val wanted = wantedWidths(measurables) { cell, measurable ->
            if (cell.takesAnyWidth() && constraints.hasBoundedWidth) Constraints.Infinity else measurable.widestWidth(cell)
        }
        val space = if (constraints.hasBoundedWidth) (constraints.maxWidth - gaps).coerceAtLeast(0) else null
        val widths = columnWidths(columns.map { it.width?.roundToPx() }, columns.map { it.share }, wanted, space, fillsWidth)
        val columnsWidth = widths.sum() + gaps
        // What spans the columns makes the grid wider, but not them. Not what is as wide as it can be anyway.
        val spanningWidth = cells.indices.filter { cells[it].column == null && !cells[it].node.takesAnyWidth() }
            .maxOfOrNull { measurables[it].widestWidth(cells[it].node) } ?: 0
        val contentWidth = maxOf(columnsWidth, minOf(spanningWidth, constraints.maxWidth))

        val placeables = cells.mapIndexed { index, cell ->
            // A Spacer in a cell mustn't take the height of the rows below.
            val maxHeight = if (cell.node.scrolls()) constraints.maxHeight else Constraints.Infinity
            measurables[index].measure(Constraints(maxWidth = if (cell.column == null) contentWidth else widths[cell.column], maxHeight = maxHeight))
        }
        val rowHeights = List(rows.size) { row -> cells.indices.filter { cells[it].row == row }.maxOfOrNull { placeables[it].height } ?: 0 }
        val shownHeights = rowHeights.mapIndexed { row, height -> (height * rows[row].share).roundToInt() }
        val contentHeight = shownHeights.sum() + rowGaps.sum()
        val width = constraints.constrainWidth(contentWidth)
        val height = constraints.constrainHeight(contentHeight)
        return layout(width, height) {
            val left = (width - contentWidth).coerceAtLeast(0) / 2
            val columnsLeft = left + (contentWidth - columnsWidth) / 2
            val top = (height - contentHeight).coerceAtLeast(0) / 2
            cells.forEachIndexed { index, cell ->
                val placeable = placeables[index]
                val cellLeft = if (cell.column == null) left else columnsLeft + widths.take(cell.column).sum() + columnGap * cell.column
                val cellWidth = if (cell.column == null) contentWidth else widths[cell.column]
                val cellTop = top + shownHeights.take(cell.row).sum() + rowGaps.take(cell.row + 1).sum()
                placeable.placeRelative(
                    cellLeft + cell.node.horizontalOptions().horizontal().align(placeable.width, cellWidth, LayoutDirection.Ltr),
                    cellTop + cell.node.verticalOptions().vertical().align(placeable.height, rowHeights[cell.row]),
                )
            }
        }
    }

    // The default would take the widths that the cells want.
    override fun IntrinsicMeasureScope.minIntrinsicWidth(measurables: List<IntrinsicMeasurable>, height: Int): Int {
        val least = wantedWidths(measurables) { cell, measurable -> if (cell.scrolls()) 0 else measurable.minIntrinsicWidth(Constraints.Infinity) }
        val widths = columnWidths(columns.map { it.width?.roundToPx() }, columns.map { it.share }, least, space = null, fillsWidth = false)
        return widths.sum() + columnSpacing.roundToPx() * (columnCount - 1).coerceAtLeast(0)
    }

    private fun <T> wantedWidths(measurables: List<T>, width: (UiNode, T) -> Int): List<Int> = List(columnCount) { column ->
        cells.indices.filter { cells[it].column == column }.maxOfOrNull { width(cells[it].node, measurables[it]) } ?: 0
    }

    private fun IntrinsicMeasurable.widestWidth(cell: UiNode): Int =
        if (cell.scrolls()) 0 else minOf(maxIntrinsicWidth(Constraints.Infinity), scrolledWidth?.value ?: Constraints.Infinity)
}

// How wide a Grid's columns are: first the ones with a width of their own, then the Auto ones, which are as wide as their widest cell as
// long as that leaves the others an equal share (shareWidth), and then the shares (*) of the rest. In a grid that doesn't fill its
// space, or whose space has no end, the shares are only as wide as their cells want.
internal fun columnWidths(own: List<Int?>, shares: List<Float?>, wanted: List<Int>, space: Int?, fillsWidth: Boolean): List<Int> {
    val widths = MutableList(own.size) { 0 }
    var left = space ?: Constraints.Infinity
    own.forEachIndexed { column, width ->
        if (width != null) {
            widths[column] = minOf(width, left)
            left -= if (space == null) 0 else widths[column]
        }
    }

    val others = own.indices.filter { own[it] == null }
    val shared = if (space == null) others.map { wanted[it] } else shareWidth(others.map { wanted[it] }, others.map { false }, left)
    others.forEachIndexed { position, column -> widths[column] = shared[position] }

    val sharing = others.filter { shares[it] != null }
    val shareSum = sharing.sumOf { shares[it]!!.toDouble() }
    val rest = if (space == null) Double.POSITIVE_INFINITY else (left - others.filter { shares[it] == null }.sumOf { widths[it] }).toDouble()
    val wantedPerShare = sharing.maxOfOrNull { widths[it] / shares[it]!!.toDouble() } ?: 0.0
    val perShare = if (space != null && fillsWidth) rest / shareSum else minOf(wantedPerShare, rest / shareSum)
    var sharesBefore = 0.0
    sharing.forEach { column ->
        // From where one ends to where the next one does, so that the rounding leaves nothing over.
        val end = sharesBefore + shares[column]!!
        widths[column] = (end * perShare).roundToInt() - (sharesBefore * perShare).roundToInt()
        sharesBefore = end
    }
    return widths
}

private fun UiNode.cells(): List<UiNode> = children.filterNot { it.takesNoPlace() }

private fun ShownChild.gridCells(): List<UiNode> = if (node.type == "GridRow") node.cells() else listOf(node)

// "Auto 1* 2* 80"
private fun UiNode.gridColumns(): List<GridColumn> = attribute("ColumnDefinitions")?.split(' ')?.map { column ->
    val size = column.removeSuffix("*").toFloatOrNull()
    when {
        column == "Auto" -> GridColumn()
        size == null -> {
            reportUnknownValue(column, "ColumnDefinitions", type)
            GridColumn()
        }
        column.endsWith("*") -> GridColumn(share = size)
        else -> GridColumn(width = size.dp)
    }
} ?: emptyList()

// Whether its columns take all the width there is.
internal fun UiNode.isGridAcrossWidth(): Boolean =
    type == "Grid" && attributes["ColumnDefinitions"]?.contains('*') == true && attributes["HorizontalOptions"] !in setOf("Start", "Center", "End")
