import SwiftUI

private let gap: CGFloat = 4

// A Chart: C# says where everything is, as parts of the area of the marks (ChartDrawing.cs). How much of the control that area takes depends
// on the values beside and below it, which are as large as the user's text size makes them. watchOS dims it by itself on the always-on
// screen.
struct ChartNode: View {
    let node: UiNode
    @Environment(\.appTheme) private var theme
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        let chart = ParsedChart(of: node, in: theme)
        let isHigh = node.number("HeightRequest") != nil || (parent == .page && node.layoutOption("VerticalOptions") == .fill)
        Canvas { context, size in
            chart.draw(in: context, size: size)
        }
        // Left and right stay where they are when the layout runs from right to left.
        .environment(\.layoutDirection, .leftToRight)
        .frame(maxWidth: .infinity, idealHeight: 100, maxHeight: isHigh ? .infinity : 100)
    }
}

private struct AxisLabel {
    let place: Double
    let hasLine: Bool
    let text: String
}

private struct ChartNote {
    let isAcross: Bool
    let place: Double
    let text: String
}

private enum ChartMark {
    case area(ShapeGeometry, BackgroundStyle, Double)
    case line(ShapeGeometry, BackgroundStyle, StrokeStyle)
    // Their left, top, right and bottom ends, and the radius of their corners.
    case bars([[Double]], BackgroundStyle, Double)
    // With their diameter.
    case points([[Double]], BackgroundStyle, Double)
}

@MainActor
private struct ParsedChart {
    // How far lines and points go beyond their place.
    private let reach: Double
    private let marks: [ChartMark]
    private let notes: [ChartNote]
    private let xLabels: [AxisLabel]
    private let yLabels: [AxisLabel]

    init(of node: UiNode, in theme: AppTheme) {
        let lines = (node.attribute("Marks") ?? "").split(separator: "\n").map { $0.split(separator: "\t", omittingEmptySubsequences: false) }
        var marks: [ChartMark] = []
        var notes: [ChartNote] = []
        for parts in lines.dropFirst() {
            if parts.count == 4, parts[0] == "note" {
                notes.append(ChartNote(isAcross: parts[1] == "y", place: Double(parts[2]) ?? 0, text: String(parts[3])))
            } else if let mark = Self.mark(parts, in: theme) {
                marks.append(mark)
            } else {
                reportUnknownValue(parts.joined(separator: " "), of: "Marks", on: node.type)
            }
        }
        reach = lines.first?.first.flatMap { Double($0) } ?? 0
        self.marks = marks
        self.notes = notes
        xLabels = Self.labels(node.attribute("XLabels"))
        yLabels = Self.labels(node.attribute("YLabels"))
    }

    func draw(in context: GraphicsContext, size: CGSize) {
        let endless = CGSize(width: CGFloat.infinity, height: .infinity)
        let xTexts = xLabels.map { context.resolve(Text(verbatim: $0.text).font(.caption2).foregroundStyle(.secondary)) }
        let yTexts = yLabels.map { context.resolve(Text(verbatim: $0.text).font(.caption2).foregroundStyle(.secondary)) }
        let xSizes = xTexts.map { $0.measure(in: endless) }
        let ySizes = yTexts.map { $0.measure(in: endless) }

        // The values of the Y axis are at the right, in the middle of their lines, those of the X axis below.
        let half = (ySizes.map(\.height).max() ?? 0) / 2
        let top = max(reach, half)
        let width = size.width - (ySizes.map { $0.width + gap }.max() ?? 0) - 2 * reach
        let height = size.height - max((xSizes.map(\.height).max() ?? 0) + reach, half) - top
        guard width > 0, height > 0 else {
            return
        }
        let area = CGRect(x: reach, y: top, width: width, height: height)

        let line = Color.secondary.opacity(0.5)
        let shownY = thinned(yLabels.count) { abs(yLabels[$0].place - yLabels[$1].place) * height >= ySizes[$0].height }
        for index in shownY {
            let y = area.minY + yLabels[index].place * height
            if yLabels[index].hasLine {
                context.fill(Path(CGRect(x: 0, y: y - 0.25, width: area.maxX + reach, height: 0.5)), with: .color(line))
            }
            context.draw(yTexts[index], at: CGPoint(x: size.width, y: y), anchor: .trailing)
        }

        // Each in the middle below its place, but not beyond the ends of the axis.
        let end = yLabels.isEmpty ? size.width : area.maxX
        let starts = zip(xLabels, xSizes).map { label, size in
            max(min(area.minX + label.place * width - size.width / 2, end - size.width), 0)
        }
        let shownX = thinned(xLabels.count) { starts[$1] - starts[$0] >= xSizes[$0].width + 2 * gap }
        for index in shownX {
            let x = area.minX + xLabels[index].place * width
            if xLabels[index].hasLine {
                context.fill(Path(CGRect(x: x - 0.25, y: area.minY, width: 0.5, height: height)), with: .color(line))
            }
            context.draw(xTexts[index], at: CGPoint(x: starts[index], y: size.height), anchor: .bottomLeading)
        }

        // A line that goes along the end of the area is as thick as anywhere else.
        var clipped = context
        clipped.clip(to: Path(area.insetBy(dx: -reach, dy: -reach)))
        for mark in marks {
            draw(mark, in: clipped, area: area)
        }
        for note in notes {
            draw(note, in: context, area: area)
        }
    }

    private func draw(_ mark: ChartMark, in context: GraphicsContext, area: CGRect) {
        func path(_ geometry: ShapeGeometry) -> Path {
            OutlineShape(geometry: geometry, inset: 0).path(in: area)
        }
        switch mark {
        case .area(let geometry, let brush, let opacity):
            var faded = context
            faded.opacity *= opacity
            faded.fill(path(geometry), with: brush.shading(in: area))
        case .line(let geometry, let brush, let style):
            context.stroke(path(geometry), with: brush.shading(in: area), style: style)
        case .bars(let bars, let brush, let radius):
            for bar in bars {
                let place = CGRect(
                    x: area.minX + bar[0] * area.width, y: area.minY + bar[1] * area.height, width: (bar[2] - bar[0]) * area.width,
                    height: (bar[3] - bar[1]) * area.height)
                let corner = min(radius, place.width / 2, place.height / 2)
                context.fill(Path(roundedRect: place, cornerRadius: corner, style: .circular), with: brush.shading(in: area))
            }
        case .points(let points, let brush, let diameter):
            for point in points {
                let place = CGRect(
                    x: area.minX + point[0] * area.width - diameter / 2, y: area.minY + point[1] * area.height - diameter / 2, width: diameter,
                    height: diameter)
                context.fill(Path(ellipseIn: place), with: brush.shading(in: area))
            }
        }
    }

    // Above a line from left to right and after one from top to bottom, or on its other side at the end of the chart.
    private func draw(_ note: ChartNote, in context: GraphicsContext, area: CGRect) {
        let text = context.resolve(Text(verbatim: note.text).font(.caption2).foregroundStyle(.primary))
        let size = text.measure(in: CGSize(width: CGFloat.infinity, height: .infinity))
        if note.isAcross {
            let y = area.minY + note.place * area.height
            let above = y - size.height - 1
            context.draw(text, at: CGPoint(x: area.minX, y: above >= 0 ? above : y + 1), anchor: .topLeading)
        } else {
            let x = area.minX + note.place * area.width
            let start = x + gap + size.width <= area.maxX ? x + gap : max(x - gap - size.width, 0)
            context.draw(text, at: CGPoint(x: start, y: area.minY), anchor: .topLeading)
        }
    }

    // Nil for one that this host doesn't know.
    private static func mark(_ parts: [Substring], in theme: AppTheme) -> ChartMark? {
        func brush(_ value: Substring) -> BackgroundStyle? {
            BackgroundStyle.parse(value.split(separator: " "), in: theme)
        }
        func geometry(_ value: Substring) -> ShapeGeometry? {
            var geometry = ShapeGeometry(value)
            geometry?.stretch = "Fill"
            return geometry
        }
        switch (parts.first, parts.count) {
        case ("area", 4):
            guard let brush = brush(parts[2]), let geometry = geometry(parts[3]) else {
                return nil
            }
            return .area(geometry, brush, Double(parts[1]) ?? 1)
        case ("line", 5):
            guard let brush = brush(parts[1]), let width = Double(parts[2]), let geometry = geometry(parts[4]) else {
                return nil
            }
            let dashes = parts[3].split(separator: " ").compactMap { Double($0) }.map { CGFloat($0 * width) }
            return .line(
                geometry, brush, StrokeStyle(lineWidth: width, lineCap: dashes.isEmpty ? .round : .butt, lineJoin: .round, dash: dashes))
        case ("bars", 4):
            guard let brush = brush(parts[1]), let radius = Double(parts[2]), let bars = groups(of: 4, in: parts[3]) else {
                return nil
            }
            return .bars(bars, brush, radius)
        case ("points", 4):
            guard let brush = brush(parts[1]), let diameter = Double(parts[2]), let points = groups(of: 2, in: parts[3]) else {
                return nil
            }
            return .points(points, brush, diameter)
        default:
            return nil
        }
    }

    private static func groups(of size: Int, in value: Substring) -> [[Double]]? {
        let numbers = value.split(separator: " ").compactMap { Double($0) }
        guard numbers.count.isMultiple(of: size) else {
            return nil
        }
        return stride(from: 0, to: numbers.count, by: size).map { Array(numbers[$0..<$0 + size]) }
    }

    private static func labels(_ value: String?) -> [AxisLabel] {
        (value ?? "").split(separator: "\n").compactMap { line in
            let parts = line.split(separator: "\t", omittingEmptySubsequences: false)
            guard parts.count == 3, let place = Double(parts[0]) else {
                return nil
            }
            return AxisLabel(place: place, hasLine: parts[1] == "1", text: String(parts[2]))
        }
    }
}

// All of them, or every second one, every third one and so on, until they have room beside each other.
private func thinned(_ count: Int, fits: (Int, Int) -> Bool) -> [Int] {
    for step in stride(from: 1, through: count, by: 1) {
        let shown = Array(stride(from: 0, to: count, by: step))
        if zip(shown, shown.dropFirst()).allSatisfy({ fits($0.0, $0.1) }) {
            return shown
        }
    }
    return []
}
