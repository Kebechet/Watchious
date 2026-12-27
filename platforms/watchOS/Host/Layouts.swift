import SwiftUI

// Spacer, ZStack, Grid and ViewThatFits. The Wear OS host lays them out the same way (VStackLayout.kt, Grid.kt).

// In a row SwiftUI's own, which takes what the others leave.
struct SpacerNode: View {
    let node: UiNode
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        let length = node.number("MinLength") ?? 0
        if parent == .row {
            Spacer(minLength: length)
        } else {
            Color.clear
                .frame(width: 0)
                .frame(minHeight: length, idealHeight: length, maxHeight: .infinity)
        }
    }
}

struct ViewThatFitsNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousLayoutParent) private var parent
    @Environment(\.watchiousPageHeight) private var pageHeight

    var body: some View {
        let children = node.placedChildren
        ViewThatFits(in: axes) {
            ForEach(children) { child in
                // Its last choice, if nothing fits, is what the page must be high enough for.
                if pageHeight == .fitting, child === children.last {
                    WholeHeightLayout {
                        NodeView(node: child, store: store)
                    }
                } else {
                    NodeView(node: child, store: store)
                }
            }
        }
        .environment(\.watchiousLayoutParent, parent == .row ? .row : .column)
        .environment(\.watchiousPageHeight, .unlimited)
        .modifier(AdaptingHeightModifier(isUsed: true, least: 0))
    }

    private var axes: Axis.Set {
        guard node.attribute("Axes") != nil else {
            return [.horizontal, .vertical]
        }
        let names = node.flags("Axes", known: ["Horizontal", "Vertical"])
        return (names.contains("Horizontal") ? Axis.Set.horizontal : []).union(names.contains("Vertical") ? .vertical : [])
    }
}

struct ZStackNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        let padding = node.thickness("Padding")
        OverlayLayout(
            fillsWidth: (parent != .row && node.layoutOption("HorizontalOptions") == .fill) || node.number("WidthRequest") != nil,
            fillsHeight: (parent == .page && node.layoutOption("VerticalOptions") == .fill) || node.number("HeightRequest") != nil,
            minimumWidth: (node.number("MinimumWidthRequest") ?? 0) - padding.leading - padding.trailing,
            minimumHeight: (node.number("MinimumHeightRequest") ?? 0) - padding.top - padding.bottom
        ) {
            ForEach(node.placedChildren.filter { $0.type != "Spacer" }) { child in
                NodeView(node: child, store: store)
            }
        }
        .containerPadding(node)
        .environment(\.watchiousLayoutParent, .overlay)
    }
}

// SwiftUI's ZStack aligns all its children alike.
private struct OverlayLayout: Layout {
    let fillsWidth: Bool
    let fillsHeight: Bool
    let minimumWidth: CGFloat
    let minimumHeight: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let sizes = subviews.map { $0.sizeInStack(proposal) }
        let width = max(sizes.map(\.width).max() ?? 0, min(minimumWidth, proposal.width ?? minimumWidth))
        let height = max(sizes.map(\.height).max() ?? 0, min(minimumHeight, proposal.height ?? minimumHeight))
        return CGSize(width: fillsWidth ? proposal.width ?? width : width, height: fillsHeight ? proposal.height ?? height : height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        for subview in subviews {
            subview.place(in: bounds, size: subview.sizeInStack(ProposedViewSize(bounds.size)))
        }
    }
}

// A column of a Grid (Grid.cs): one that is Auto has neither a width nor a share.
struct GridColumn: Equatable {
    var width: CGFloat?
    var share: CGFloat?
}

private struct GridCell: Equatable {
    var row = 0
    // Nil for a child of the Grid that isn't in a GridRow, which spans them all.
    var column: Int?
    var takesAnyWidth = false
}

private struct GridCellKey: LayoutValueKey {
    static let defaultValue = GridCell()
}

struct GridNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousScrolledWidth) private var scrolledWidth

    var body: some View {
        let rows = node.placedChildren.filter { $0.type != "GridRow" || !$0.placedChildren.isEmpty }
        GridLayout(
            definedColumns: node.gridColumns,
            fillsWidth: !node.keepsOwnWidth || node.number("WidthRequest") != nil,
            columnSpacing: node.number("ColumnSpacing"),
            rowSpacing: node.number("RowSpacing"),
            scrolledWidth: scrolledWidth
        ) {
            ForEach(Array(rows.enumerated()), id: \.element.id) { row, child in
                if child.type == "GridRow" {
                    ForEach(Array(child.placedChildren.enumerated()), id: \.element.id) { column, cell in
                        cellView(cell, row: row, column: column)
                    }
                } else {
                    cellView(child, row: row, column: nil)
                }
            }
        }
        .containerPadding(node)
        .environment(\.watchiousLayoutParent, .stack)
        .environment(\.watchiousPageHeight, .unlimited)
        .environment(\.watchiousScrolledWidth, nil)
    }

    private func cellView(_ cell: UiNode, row: Int, column: Int?) -> some View {
        NodeView(node: cell, store: store)
            .layoutValue(key: GridCellKey.self, value: GridCell(row: row, column: column, takesAnyWidth: cell.takesAnyWidth))
    }
}

// Not SwiftUI's Grid, which has neither shares nor columns with a width of their own.
private struct GridLayout: Layout {
    let definedColumns: [GridColumn]
    let fillsWidth: Bool
    // Nil leaves the spacing to SwiftUI, as in its own Grid and in a VStack without spacing.
    let columnSpacing: CGFloat?
    let rowSpacing: CGFloat?
    // How wide a cell can be in a row that has no end.
    let scrolledWidth: CGFloat?

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let grid = arrange(subviews, width: proposal.width)
        let takesAll = proposal.width == .infinity && fillsWidth && definedColumns.contains { $0.share != nil }
        return CGSize(width: takesAll ? .infinity : grid.width, height: grid.rowHeights.reduce(0, +) + grid.rowGaps.reduce(0, +))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        // Its own width can be a hair less than what its columns add up to again, and a text would wrap.
        let grid = arrange(subviews, width: bounds.width + 0.01)
        let left = bounds.minX + (bounds.width - grid.width) / 2
        let columnsLeft = left + (grid.width - grid.columnsWidth) / 2
        for (subview, size) in zip(subviews, grid.sizes) {
            let cell = subview[GridCellKey.self]
            let y = bounds.minY + grid.rowHeights.prefix(cell.row).reduce(0, +) + grid.rowGaps.prefix(cell.row).reduce(0, +)
            let x = cell.column.map { columnsLeft + grid.columnWidths.prefix($0).reduce(0, +) + grid.columnGaps.prefix($0).reduce(0, +) } ?? left
            let width = cell.column.map { grid.columnWidths[$0] } ?? grid.width
            subview.place(in: CGRect(x: x, y: y, width: width, height: grid.rowHeights[cell.row]), size: size)
        }
    }

    private struct Arrangement {
        let columnWidths: [CGFloat]
        let columnGaps: [CGFloat]
        let columnsWidth: CGFloat
        let width: CGFloat
        let sizes: [CGSize]
        let rowHeights: [CGFloat]
        let rowGaps: [CGFloat]
    }

    private func arrange(_ subviews: Subviews, width: CGFloat?) -> Arrangement {
        let cells = subviews.map { $0[GridCellKey.self] }
        let columnCount = max(definedColumns.count, (cells.compactMap(\.column).max() ?? -1) + 1)
        let columns = (0..<columnCount).map { $0 < definedColumns.count ? definedColumns[$0] : GridColumn() }
        let rowCount = (cells.map(\.row).max() ?? -1) + 1
        let columnGaps = gaps(columnSpacing, count: columnCount, between: subviews, along: .horizontal) { first, second, column in
            first.row == second.row && first.column == column && second.column == column + 1
        }
        let rowGaps = gaps(rowSpacing, count: rowCount, between: subviews, along: .vertical) { first, second, row in
            first.row == row && second.row == row + 1 && (first.column == nil || second.column == nil || first.column == second.column)
        }
        let space = width.flatMap { $0 == .infinity ? nil : max($0 - columnGaps.reduce(0, +), 0) }

        var wanted = [CGFloat](repeating: 0, count: columnCount)
        // What spans the columns makes the grid wider, but not them. Not what is as wide as it can be anyway.
        var spanningWidth: CGFloat = 0
        for (subview, cell) in zip(subviews, cells) {
            var ideal = subview.sizeThatFits(.unspecified).width
            if space == nil, let scrolledWidth {
                ideal = cell.takesAnyWidth ? scrolledWidth : min(ideal, scrolledWidth)
            }
            if let column = cell.column {
                wanted[column] = max(wanted[column], cell.takesAnyWidth && space != nil ? .infinity : ideal)
            } else if !cell.takesAnyWidth {
                spanningWidth = max(spanningWidth, ideal)
            }
        }
        let columnWidths = gridColumnWidths(columns, wanted: wanted, space: space, fillsWidth: fillsWidth)
        let columnsWidth = columnWidths.reduce(0, +) + columnGaps.reduce(0, +)
        let gridWidth = max(columnsWidth, min(spanningWidth, width ?? spanningWidth))

        let sizes = zip(subviews, cells).map { subview, cell in
            // A Spacer in a cell mustn't take the height of the rows below.
            subview.sizeInStack(ProposedViewSize(width: cell.column.map { columnWidths[$0] } ?? gridWidth, height: nil))
        }
        var rowHeights = [CGFloat](repeating: 0, count: rowCount)
        for (cell, size) in zip(cells, sizes) {
            rowHeights[cell.row] = max(rowHeights[cell.row], size.height)
        }
        return Arrangement(
            columnWidths: columnWidths, columnGaps: columnGaps, columnsWidth: columnsWidth, width: gridWidth, sizes: sizes, rowHeights: rowHeights,
            rowGaps: rowGaps)
    }

    // Between each row or column and the next one: the largest that SwiftUI wants between two cells there.
    private func gaps(
        _ spacing: CGFloat?, count: Int, between subviews: Subviews, along axis: Axis, areNeighbors: (GridCell, GridCell, Int) -> Bool
    ) -> [CGFloat] {
        (0..<max(count - 1, 0)).map { index in
            spacing ?? subviews.flatMap { first in
                subviews
                    .filter { areNeighbors(first[GridCellKey.self], $0[GridCellKey.self], index) }
                    .map { first.spacing.distance(to: $0.spacing, along: axis) }
            }.max() ?? 0
        }
    }
}

// How wide a Grid's columns are: first the ones with a width of their own, then the Auto ones, which are as wide as their widest cell as
// long as that leaves the others an equal share, and then the shares (*) of the rest. In a grid that doesn't fill its space, or whose
// space has no end (nil), the shares are only as wide as their cells want.
func gridColumnWidths(_ columns: [GridColumn], wanted: [CGFloat], space: CGFloat?, fillsWidth: Bool) -> [CGFloat] {
    var widths = columns.map { $0.width ?? 0 }
    var left = space ?? .infinity
    for index in columns.indices where columns[index].width != nil {
        widths[index] = min(widths[index], left)
        left -= widths[index]
    }

    let others = columns.indices.filter { columns[$0].width == nil }
    var unshared = left
    for (position, index) in others.sorted(by: { wanted[$0] < wanted[$1] }).enumerated() {
        widths[index] = min(wanted[index], unshared / CGFloat(others.count - position))
        unshared -= widths[index]
    }

    let sharing = others.filter { columns[$0].share != nil }
    let shares = sharing.compactMap { columns[$0].share }.reduce(0, +)
    guard shares > 0 else {
        return widths
    }
    let rest = left - others.filter { columns[$0].share == nil }.map { widths[$0] }.reduce(0, +)
    let wantedPerShare = sharing.map { widths[$0] / (columns[$0].share ?? 1) }.max() ?? 0
    let perShare = space != nil && fillsWidth ? rest / shares : min(wantedPerShare, rest / shares)
    for index in sharing {
        widths[index] = perShare * (columns[index].share ?? 0)
    }
    return widths
}

extension UiNode {
    // "Auto 1* 2* 80"
    fileprivate var gridColumns: [GridColumn] {
        (attribute("ColumnDefinitions") ?? "").split(separator: " ").map { column in
            let isShare = column.hasSuffix("*")
            if column == "Auto" {
                return GridColumn()
            }
            guard let size = Double(isShare ? column.dropLast() : column) else {
                reportUnknownValue(String(column), of: "ColumnDefinitions", on: type)
                return GridColumn()
            }
            return isShare ? GridColumn(share: size) : GridColumn(width: size)
        }
    }

    // Whether a Spacer in it makes it as high as it can be.
    var fillsHeight: Bool {
        guard !isInvisible, attributes["HeightRequest"] == nil else {
            return false
        }
        switch type {
        case "VStack", "DigitalCrownRotation":
            return children.contains { $0.type == "Spacer" || $0.fillsHeight }
        case "HStack", "ZStack", "ViewThatFits":
            return children.contains { $0.fillsHeight }
        default:
            return false
        }
    }

    // Whether what it shows depends on the height it gets, which is then what the controls around it leave. In a Grid, a List and a
    // ScrollView the height has no end.
    var adaptsToHeight: Bool {
        !isInvisible
            && (type == "ViewThatFits" || isPicture
                || (!["Grid", "List", "ScrollView", "HorizontalScrollView", "TabView"].contains(type) && children.contains { $0.adaptsToHeight }))
    }

    // It is as large as there is space for, unless it has a height of its own.
    var isPicture: Bool {
        attributes["HeightRequest"] == nil && (type == "NativeView" || (type == "Image" && attributes["Source"] != nil))
    }

    // Whether it is as wide as its place, whatever is in it.
    var takesAnyWidth: Bool {
        guard !isInvisible, attributes["WidthRequest"] == nil else {
            return false
        }
        switch type {
        case "List", "ScrollView", "HorizontalScrollView", "TabView", "PickerGroup", "TextField", "Editor", "Slider", "Stepper", "Chart":
            return true
        case "ProgressView":
            return attributes["Style"] == "Linear"
        case "Gauge":
            return !["Circular", "CircularCapacity"].contains(attributes["Style"])
        case "Grid" where attributes["ColumnDefinitions"]?.contains("*") == true && !keepsOwnWidth:
            return true
        case "HStack" where children.contains { $0.type == "Spacer" }:
            return true
        default:
            return children.contains { $0.takesAnyWidth }
        }
    }
}
