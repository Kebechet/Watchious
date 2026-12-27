import SwiftUI

// The shapes of Watchious.Controls.Shapes, whose outline C# sends as numbers (Shape.cs). The dimmed always-on screen shows them as they
// are, as watchOS dims them by itself.
struct ShapeNode: View {
    let node: UiNode
    @Environment(\.appTheme) private var theme
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        let geometry = ShapeGeometry(of: node)
        let thickness = node.number("StrokeThickness") ?? 1
        let stroke = thickness > 0 ? BackgroundStyle(of: node, "Stroke", in: theme) : nil
        let size = geometry.size(thickness: stroke == nil ? 0 : thickness)
        let isWide = node.number("WidthRequest") != nil || (parent != .row && node.layoutOption("HorizontalOptions") == .fill)
        let isHigh = node.number("HeightRequest") != nil || (parent == .page && node.layoutOption("VerticalOptions") == .fill)
        drawing(geometry, stroke: stroke, thickness: thickness)
            // Left and right stay where they are when the layout runs from right to left.
            .environment(\.layoutDirection, .leftToRight)
            .frame(
                idealWidth: size.width, maxWidth: isWide ? .infinity : size.width,
                idealHeight: size.height, maxHeight: isHigh ? .infinity : size.height)
    }

    @ViewBuilder
    private func drawing(_ geometry: ShapeGeometry, stroke: BackgroundStyle?, thickness: CGFloat) -> some View {
        let outline = OutlineShape(geometry: geometry, inset: stroke == nil ? 0 : thickness / 2)
        let layers = ZStack {
            if let fill = BackgroundStyle(of: node, "Fill", in: theme) {
                BackgroundView(style: fill)
                    .clipShape(outline, style: FillStyle(eoFill: geometry.kind != "Nonzero"))
            }
            if let stroke {
                BackgroundView(style: stroke)
                    .mask {
                        outline.stroke(style: pen(thickness))
                    }
            }
        }
        // Another kind of outline can't be reached by moving this one's points, so it is there at once.
        .id(geometry.kind + geometry.commands)
        .transition(.identity)
        if geometry.stretch == "UniformToFill" {
            layers.clipped()
        } else {
            layers
        }
    }

    private func pen(_ thickness: CGFloat) -> StrokeStyle {
        let dashes = (node.attribute("StrokeDashArray") ?? "").split(separator: " ").compactMap { Double($0) }
        return StrokeStyle(lineWidth: thickness, lineCap: lineCap, lineJoin: lineJoin, dash: dashes.map { $0 * thickness })
    }

    private var lineCap: CGLineCap {
        switch node.attribute("StrokeLineCap") {
        case "Flat", nil:
            return .butt
        case "Square":
            return .square
        case "Round":
            return .round
        case let cap?:
            reportUnknownValue(cap, of: "StrokeLineCap", on: node.type)
            return .butt
        }
    }

    private var lineJoin: CGLineJoin {
        switch node.attribute("StrokeLineJoin") {
        case "Miter", nil:
            return .miter
        case "Bevel":
            return .bevel
        case "Round":
            return .round
        case let join?:
            reportUnknownValue(join, of: "StrokeLineJoin", on: node.type)
            return .miter
        }
    }
}

// kind is "rectangle" with the radii of its corners from the top left one clockwise, "ellipse", "arc" with its start and length in degrees
// clockwise from the top, or how a path is filled ("EvenOdd", "Nonzero"). A path has the letters of its commands, and in front of their
// numbers its left, top, right and bottom end.
struct ShapeGeometry: Equatable {
    private static let numbersOfKind = ["rectangle": 4, "ellipse": 0, "arc": 2]
    private static let numbersOfCommand: [Character: Int] = ["M": 2, "L": 2, "C": 6, "Z": 0]

    var kind = "rectangle"
    var numbers: [Double] = [0, 0, 0, 0]
    var commands = ""
    var stretch = "None"

    init(of node: UiNode) {
        let value = node.attribute("Geometry") ?? ""
        if !parse(value.split(separator: " ")) {
            reportUnknownValue(value, of: "Geometry", on: node.type)
        }
        switch node.attribute("Stretch") {
        case "None", nil:
            break
        case let stretch? where ["Fill", "Uniform", "UniformToFill"].contains(stretch):
            self.stretch = stretch
        case let stretch?:
            reportUnknownValue(stretch, of: "Stretch", on: node.type)
        }
    }

    // A path that isn't scaled takes the room from the control's top left to its furthest point.
    func size(thickness: CGFloat) -> CGSize {
        guard !commands.isEmpty, stretch == "None" else {
            return CGSize(width: 40, height: 40)
        }
        return CGSize(width: max(numbers[2] + thickness / 2, 0), height: max(numbers[3] + thickness / 2, 0))
    }

    private mutating func parse(_ parts: [Substring]) -> Bool {
        guard let name = parts.first else {
            return false
        }
        guard name == "path" else {
            let numbers = parts.dropFirst().compactMap { Double($0) }
            guard Self.numbersOfKind[String(name)] == numbers.count, numbers.count == parts.count - 1 else {
                return false
            }
            self.numbers = numbers
            kind = String(name)
            return true
        }
        let rest = parts.dropFirst(2)
        let numbers = rest.compactMap { Double($0) }
        let commands = rest.filter { Double($0) == nil }.joined()
        let counts = commands.compactMap { Self.numbersOfCommand[$0] }
        guard parts.count > 1, counts.count == commands.count, numbers.count == 4 + counts.reduce(0, +) else {
            return false
        }
        self.numbers = numbers
        // Without commands it is an empty one.
        self.commands = commands.isEmpty ? "Z" : commands
        kind = String(parts[1])
        return true
    }
}

private struct OutlineShape: Shape {
    var geometry: ShapeGeometry
    // Half the line's thickness, so that it stays within the control.
    var inset: CGFloat

    var animatableData: AnimatablePair<MovingNumbers, CGFloat> {
        get { AnimatablePair(MovingNumbers(values: geometry.numbers), inset) }
        set {
            geometry.numbers = newValue.first.values
            inset = newValue.second
        }
    }

    func path(in rect: CGRect) -> Path {
        let inset = min(inset, min(rect.width, rect.height) / 2)
        let area = rect.insetBy(dx: inset, dy: inset)
        let numbers = geometry.numbers
        if !geometry.commands.isEmpty {
            return path(of: numbers, in: area)
        }
        switch geometry.kind {
        case "ellipse":
            return Path(ellipseIn: area)
        case "arc":
            var path = Path()
            path.addRelativeArc(
                center: .zero, radius: 1, startAngle: .degrees(numbers[0] - 90), delta: .degrees(numbers[1]),
                transform: CGAffineTransform(translationX: area.midX, y: area.midY).scaledBy(x: area.width / 2, y: area.height / 2))
            return path
        default:
            let radii = numbers.map { min(max($0 - inset, 0), min(area.width, area.height) / 2) }
            return Path(
                roundedRect: area,
                cornerRadii: RectangleCornerRadii(
                    topLeading: radii[0], bottomLeading: radii[3], bottomTrailing: radii[2], topTrailing: radii[1]),
                style: .circular)
        }
    }

    private func path(of numbers: [Double], in area: CGRect) -> Path {
        let bounds = CGRect(x: numbers[0], y: numbers[1], width: numbers[2] - numbers[0], height: numbers[3] - numbers[1])
        let scale = scale(from: bounds.size, to: area.size)
        let isMoved = geometry.stretch != "None"
        let left = isMoved ? area.midX - bounds.midX * scale.width : 0
        let top = isMoved ? area.midY - bounds.midY * scale.height : 0
        var index = 4
        func point() -> CGPoint {
            defer { index += 2 }
            return CGPoint(x: left + numbers[index] * scale.width, y: top + numbers[index + 1] * scale.height)
        }
        var path = Path()
        for command in geometry.commands {
            switch command {
            case "M":
                path.move(to: point())
            case "L":
                path.addLine(to: point())
            case "C":
                let first = point()
                let second = point()
                path.addCurve(to: point(), control1: first, control2: second)
            default:
                // An empty path has nothing to close.
                if !path.isEmpty {
                    path.closeSubpath()
                }
            }
        }
        return path
    }

    // A path without a width or height, such as a straight line, has nothing to scale there.
    private func scale(from path: CGSize, to area: CGSize) -> CGSize {
        let across = path.width > 0 ? area.width / path.width : nil
        let down = path.height > 0 ? area.height / path.height : nil
        switch geometry.stretch {
        case "Fill":
            return CGSize(width: across ?? 1, height: down ?? 1)
        case "Uniform":
            let scale = [across, down].compactMap { $0 }.min() ?? 1
            return CGSize(width: scale, height: scale)
        case "UniformToFill":
            let scale = [across, down].compactMap { $0 }.max() ?? 1
            return CGSize(width: scale, height: scale)
        default:
            return CGSize(width: 1, height: 1)
        }
    }
}

// SwiftUI moves each of them to its new value.
private struct MovingNumbers: VectorArithmetic {
    var values: [Double]

    static let zero = MovingNumbers(values: [])

    static func + (first: MovingNumbers, second: MovingNumbers) -> MovingNumbers {
        combine(first, second, +)
    }

    static func - (first: MovingNumbers, second: MovingNumbers) -> MovingNumbers {
        combine(first, second, -)
    }

    mutating func scale(by factor: Double) {
        values = values.map { $0 * factor }
    }

    var magnitudeSquared: Double {
        values.reduce(0) { $0 + $1 * $1 }
    }

    // zero has none, whatever the others have.
    private static func combine(_ first: MovingNumbers, _ second: MovingNumbers, _ operation: (Double, Double) -> Double) -> MovingNumbers {
        MovingNumbers(values: (0..<max(first.values.count, second.values.count)).map { index in
            operation(index < first.values.count ? first.values[index] : 0, index < second.values.count ? second.values[index] : 0)
        })
    }
}
