import SwiftUI

// A GraphicsView: what the app's C# drew, which RecordingCanvas.cs wrote down step by step. watchOS dims it by itself on the always-on
// screen.
struct DrawingNode: View {
    let node: UiNode
    @Environment(\.appTheme) private var theme

    var body: some View {
        let drawing = Drawing(of: node, in: theme)
        Canvas { context, size in
            drawing.draw(in: context, size: size)
        } symbols: {
            // Only a view can have its lines at the right, or in the middle.
            ForEach(drawing.boxes) { box in
                box.tag(box.id)
            }
        }
        // Left and right stay where they are when the layout runs from right to left.
        .environment(\.layoutDirection, .leftToRight)
        .modifier(DrawnSizeModifier(node: node, size: drawing.size))
    }
}

// A drawn control is as large as what it draws, or as its options say.
struct DrawnSizeModifier: ViewModifier {
    let node: UiNode
    let size: CGSize
    @Environment(\.watchiousLayoutParent) private var parent

    func body(content: Content) -> some View {
        let isWide = node.number("WidthRequest") != nil || (parent != .row && node.layoutOption("HorizontalOptions") == .fill)
        let isHigh = node.number("HeightRequest") != nil || (parent == .page && node.layoutOption("VerticalOptions") == .fill)
        content
            .frame(
                idealWidth: size.width, maxWidth: isWide ? .infinity : size.width,
                idealHeight: size.height, maxHeight: isHigh ? .infinity : size.height)
    }
}

@MainActor
private struct Drawing {
    private(set) var size = CGSize.zero
    private(set) var boxes: [TextBox] = []
    private var steps: [DrawingStep] = []

    init(of node: UiNode, in theme: AppTheme) {
        let lines = (node.attribute("Drawing") ?? "").split(separator: "\n", omittingEmptySubsequences: false)
        guard let first = lines.first, let numbers = numbers(first), numbers.count == 2 else {
            reportUnknownValue(String(lines.first ?? ""), of: "Drawing", on: node.type)
            return
        }
        size = CGSize(width: numbers[0], height: numbers[1])
        for line in lines.dropFirst() {
            let parts = line.split(separator: "\t", omittingEmptySubsequences: false)
            if let step = step(parts, on: node, in: theme) {
                steps.append(step)
            } else {
                reportUnknownValue(String(line), of: "Drawing", on: node.type)
            }
        }
    }

    // As large as fits, in the middle.
    func draw(in canvas: GraphicsContext, size: CGSize) {
        guard self.size.width > 0, self.size.height > 0 else {
            return
        }
        let scale = min(size.width / self.size.width, size.height / self.size.height)
        var context = canvas
        context.translateBy(x: (size.width - self.size.width * scale) / 2, y: (size.height - self.size.height * scale) / 2)
        context.scaleBy(x: scale, y: scale)
        // A context keeps its place, clip and opacity in itself, so a copy is what a restore goes back to.
        var saved: [GraphicsContext] = []
        for step in steps {
            switch step {
            case .save:
                saved.append(context)
            case .restore:
                context = saved.popLast() ?? context
            case .transform(let transform):
                context.concatenate(transform)
            case .clip(let form):
                context.clip(to: form.path, style: form.style)
            case .fill(let form, let brush, let area, let opacity):
                context.faded(by: opacity).fill(form.path, with: brush.shading(in: area), style: form.style)
            case .line(let form, let color, let pen, let opacity):
                context.faded(by: opacity).stroke(form.path, with: .color(color), style: pen)
            case .text(let text, let point, let anchor, let opacity):
                let endless = CGSize(width: CGFloat.infinity, height: .infinity)
                let resolved = context.resolve(text)
                let start = CGPoint(
                    x: point.x - anchor * resolved.measure(in: endless).width,
                    y: point.y - resolved.firstBaseline(in: endless))
                context.faded(by: opacity).draw(resolved, at: start, anchor: .topLeading)
            case .box(let id, let place, let opacity):
                if let symbol = context.resolveSymbol(id: id) {
                    context.faded(by: opacity).draw(symbol, at: place, anchor: .topLeading)
                }
            }
        }
    }

    // Nil for one that this host doesn't know.
    private mutating func step(_ parts: [Substring], on node: UiNode, in theme: AppTheme) -> DrawingStep? {
        switch (parts[0], parts.count) {
        case ("save", 1):
            return .save
        case ("restore", 1):
            return .restore
        case ("transform", 2):
            guard let matrix = numbers(parts[1]), matrix.count == 6 else {
                return nil
            }
            return .transform(CGAffineTransform(a: matrix[0], b: matrix[1], c: matrix[2], d: matrix[3], tx: matrix[4], ty: matrix[5]))
        case ("clip", 2):
            return Form(parts[1]).map { .clip($0) }
        case ("fill", 5):
            guard let brush = BackgroundStyle.parse(parts[2].split(separator: " "), in: theme), let form = Form(parts[4]) else {
                return nil
            }
            let area = numbers(parts[3]) ?? []
            return .fill(
                form, brush, area.count == 4 ? CGRect(x: area[0], y: area[1], width: area[2], height: area[3]) : .zero, Double(parts[1]) ?? 1)
        case ("line", 5):
            guard let color = theme.color(parts[2]), let pen = pen(parts[3].split(separator: " ")), let form = Form(parts[4]) else {
                return nil
            }
            return .line(form, color, pen, Double(parts[1]) ?? 1)
        case ("text", 7):
            return text(parts, on: node, in: theme)
        default:
            return nil
        }
    }

    private mutating func text(_ parts: [Substring], on node: UiNode, in theme: AppTheme) -> DrawingStep? {
        let place = parts[5].split(separator: " ")
        let numbersOfPlace = place.compactMap { Double($0) }
        let alignment = place.dropFirst(numbersOfPlace.count)
        guard
            let color = theme.color(parts[2]),
            let look = numbers(parts[3]), look.count == 2,
            numbersOfPlace.count == 2 * alignment.count,
            let horizontal = alignment.first.flatMap(horizontalAlignment)
        else {
            return nil
        }
        // Neither follows the watch's text size, as nothing else in the drawing does.
        let ownFont = parts[4].isEmpty ? nil : theme.fontName(String(parts[4]), on: node.type)
        let font = ownFont.map { Font.custom($0, fixedSize: look[0]) } ?? .system(size: look[0], weight: weight(look[1]))
        // C# sends a new line as this, as a line of its own is another step.
        let text = Text(verbatim: parts[6].replacingOccurrences(of: "\u{2028}", with: "\n")).font(font).foregroundStyle(color)
        let point = CGPoint(x: numbersOfPlace[0], y: numbersOfPlace[1])
        let opacity = Double(parts[1]) ?? 1
        guard alignment.count == 2 else {
            return .text(text, point, horizontal == .leading ? 0 : horizontal == .trailing ? 1 : 0.5, opacity)
        }
        guard let vertical = verticalAlignment(alignment[alignment.startIndex + 1]) else {
            return nil
        }
        let box = TextBox(
            id: boxes.count, text: text, size: CGSize(width: numbersOfPlace[2], height: numbersOfPlace[3]), horizontal: horizontal,
            vertical: vertical)
        boxes.append(box)
        return .box(box.id, point, opacity)
    }
}

private enum DrawingStep {
    case save
    case restore
    case transform(CGAffineTransform)
    case clip(Form)
    case fill(Form, BackgroundStyle, CGRect, Double)
    case line(Form, Color, StrokeStyle, Double)
    // With the part of its width that is before the point, on which its letters stand.
    case text(Text, CGPoint, CGFloat, Double)
    case box(Int, CGPoint, Double)
}

private struct Form {
    let path: Path
    let style: FillStyle

    init?(_ value: Substring) {
        guard let geometry = ShapeGeometry(value) else {
            return nil
        }
        path = OutlineShape(geometry: geometry, inset: 0).path(in: .zero)
        style = FillStyle(eoFill: geometry.kind != "Nonzero")
    }
}

private struct TextBox: View, Identifiable {
    let id: Int
    let text: Text
    let size: CGSize
    let horizontal: HorizontalAlignment
    let vertical: VerticalAlignment

    var body: some View {
        text
            .multilineTextAlignment(horizontal == .leading ? .leading : horizontal == .trailing ? .trailing : .center)
            // One that is too high goes on below, where it would else end with three dots.
            .fixedSize(horizontal: false, vertical: true)
            .frame(width: size.width, height: size.height, alignment: Alignment(horizontal: horizontal, vertical: vertical))
    }
}

extension GraphicsContext {
    fileprivate func faded(by opacity: Double) -> GraphicsContext {
        var context = self
        context.opacity *= opacity
        return context
    }
}

extension BackgroundStyle {
    fileprivate func shading(in area: CGRect) -> GraphicsContext.Shading {
        func point(_ unit: UnitPoint) -> CGPoint {
            CGPoint(x: area.minX + unit.x * area.width, y: area.minY + unit.y * area.height)
        }
        switch self {
        case .color(let color):
            return .color(color)
        case .linear(let stops, let start, let end):
            return .linearGradient(Gradient(stops: stops), startPoint: point(start), endPoint: point(end))
        case .radial(let stops, let center, let radius):
            return .radialGradient(
                Gradient(stops: stops), center: point(center), startRadius: 0,
                endRadius: max(radius * max(area.width, area.height), 0.5))
        }
    }
}

private func numbers(_ text: Substring) -> [Double]? {
    let parts = text.split(separator: " ")
    let numbers = parts.compactMap { Double($0) }
    return numbers.count == parts.count ? numbers : nil
}

// "width cap join miterLimit dashOffset" and the dashes.
private func pen(_ parts: [Substring]) -> StrokeStyle? {
    guard parts.count >= 5, let width = Double(parts[0]), let miterLimit = Double(parts[3]), let phase = Double(parts[4]) else {
        return nil
    }
    let caps: [Substring: CGLineCap] = ["Butt": .butt, "Round": .round, "Square": .square]
    let joins: [Substring: CGLineJoin] = ["Miter": .miter, "Round": .round, "Bevel": .bevel]
    guard let cap = caps[parts[1]], let join = joins[parts[2]] else {
        return nil
    }
    let dashes = parts.dropFirst(5).compactMap { Double($0) }
    return StrokeStyle(lineWidth: width, lineCap: cap, lineJoin: join, miterLimit: miterLimit, dash: dashes.map { CGFloat($0) }, dashPhase: phase)
}

private func horizontalAlignment(_ name: Substring) -> HorizontalAlignment? {
    let alignments: [Substring: HorizontalAlignment] = ["Left": .leading, "Center": .center, "Right": .trailing]
    return alignments[name]
}

private func verticalAlignment(_ name: Substring) -> VerticalAlignment? {
    let alignments: [Substring: VerticalAlignment] = ["Top": .top, "Center": .center, "Bottom": .bottom]
    return alignments[name]
}

private func weight(_ number: Double) -> Font.Weight {
    let weights: [Font.Weight] = [.ultraLight, .thin, .light, .regular, .medium, .semibold, .bold, .heavy, .black]
    return weights[min(max(Int((number / 100).rounded()), 1), 9) - 1]
}
