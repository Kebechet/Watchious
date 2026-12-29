import Foundation
import SwiftUI
import WatchKit

// Looks at a page as a user does who scrolls through it, and says what can't be read there. The texts are where SwiftUI says it has
// put them.
@MainActor
final class PagesCheck {
    static let shared = PagesCheck()

    // The Text page shows what LineBreakMode and MaxLines do.
    private static let cutOnPurpose: Set<String> = ["Three sets of twelve squats, then rest for a minute"]

    private struct Line {
        let rect: CGRect
        let first: Int
        let last: Int
    }

    private struct ShownText {
        // Nil for one that SwiftUI writes itself, such as a date.
        let text: String?
        let control: UInt32?
        let lines: [Line]
        let isCut: Bool

        var name: String {
            text.map { "\"\($0)\"" } ?? control.map { "the time that control \($0) shows" }
                ?? "a text of \((lines.map(\.last).max() ?? -1) + 1) characters"
        }
    }

    // By the id of the page.
    private var texts: [UInt32: [ShownText]] = [:]
    private var findings: Set<String> = []
    // Whether the user can bring it onto the screen as a whole.
    private var reached: [String: Bool] = [:]
    // Whether two texts lie on each other in each picture that has both. Those of the content scroll under those of the toolbar.
    private var overlaps: [String: Bool] = [:]

    func start() {
        texts = [:]
        findings = []
        reached = [:]
        overlaps = [:]
    }

    func report(_ page: UiNode, _ layouts: Text.LayoutKey.Value, _ geometry: GeometryProxy) {
        let place = geometry.frame(in: .global).origin
        texts[page.id] = layouts.map { item in
            let origin = geometry[item.origin]
            let lines = item.layout.compactMap { line -> Line? in
                let characters = line.flatMap(\.characterIndices)
                guard let first = characters.min(), let last = characters.max() else {
                    return nil
                }
                let start = CharacterIndexes.value(of: first)
                return Line(
                    rect: line.typographicBounds.rect.offsetBy(dx: origin.x + place.x, dy: origin.y + place.y), first: start,
                    last: CharacterIndexes.value(of: last))
            }
            let runs = item.layout.lazy.flatMap { $0 }
            return ShownText(
                text: runs.compactMap { $0[TextName.self]?.name }.first, control: runs.compactMap { $0[TextControl.self]?.id }.first, lines: lines,
                isCut: item.layout.isTruncated)
        }
    }

    func check() {
        let screen = WKInterfaceDevice.current().screenBounds
        let page = WatchiousStore.shared.navigationStack?.children.last { $0.type == "Page" }
        let shown = page.flatMap { texts[$0.id] } ?? []
        let views = Self.shownViews()
        // The innermost view tells where the clock and the title end.
        let top = views.filter { ($0.value(forKey: "bounds") as? CGRect)?.height == screen.height }
            .map { Self.insets(of: $0, "safeAreaInsets").top }.last { $0 > 0 } ?? 0
        // A List draws a row smaller at the screen's edge, and SwiftUI goes on telling where its lines started there.
        let isList = views.contains { $0.isKind(of: NSClassFromString("UICollectionView")!) }
        for text in shown {
            if text.isCut, !Self.cutOnPurpose.contains(text.text ?? "") {
                findings.insert("\(text.name) is cut")
            }
            for (index, line) in text.lines.enumerated() {
                let isWhole = line.rect.minY >= top - 1 && line.rect.maxY <= screen.maxY + 1
                    && (isList ? line.rect.width <= screen.width : line.rect.minX >= -1 && line.rect.maxX <= screen.maxX + 1)
                let name = "Line \(index + 1) of \(text.name)"
                reached[name] = reached[name, default: false] || isWhole
                // A hyphen has the number of the letter before it, which is also the first of the next line.
                if index + 1 < text.lines.count, text.lines[index + 1].first == line.last + 1, let string = text.text, Self.couldBeWhole(string, line) {
                    let characters = Array(string.utf16)
                    let parts = [characters[line.last], characters[line.last + 1]].map { Character(Unicode.Scalar($0) ?? " ") }
                    if parts.allSatisfy({ $0.isLetter || $0.isNumber }) {
                        findings.insert("\(text.name) is broken after \"\(String(decoding: characters[...line.last], as: UTF16.self))\"")
                    }
                }
            }
        }
        for (index, text) in shown.enumerated() {
            for other in shown.dropFirst(index + 1) {
                let isOverlap = text.lines.contains { line in
                    other.lines.contains { line.rect.insetBy(dx: 1, dy: 3).intersects($0.rect.insetBy(dx: 1, dy: 3)) }
                }
                let areOnScreen = (text.lines + other.lines).contains { $0.rect.intersects(screen) }
                if areOnScreen {
                    let pair = "\(text.name) and \(other.name)"
                    overlaps[pair] = overlaps[pair, default: true] && isOverlap
                }
            }
        }
    }

    static var step: CGFloat = 0.4
    static var way = ""
    var finish: (() -> Void)?

    // Where SwiftUI says that the texts without a name are, and which views are drawn smaller.
    func dump(_ title: String) -> [String] {
        let page = WatchiousStore.shared.navigationStack?.children.last { $0.type == "Page" }
        let shown = page.flatMap { texts[$0.id] } ?? []
        func round(_ value: CGFloat) -> String { String(format: "%.1f", Double(value)) }
        var lines = shown.filter { $0.text == nil }.flatMap { text in
            text.lines.map { "\(title) TEXT \(text.name) x \(round($0.rect.minX)) y \(round($0.rect.minY)) w \(round($0.rect.width)) h \(round($0.rect.height))" }
        }
        func scale(_ view: NSObject) -> CGFloat {
            ((view.value(forKey: "layer") as? NSObject)?.value(forKeyPath: "transform.scale.y") as? NSNumber).map { CGFloat($0.doubleValue) } ?? 1
        }
        func walk(_ view: NSObject, _ origin: CGPoint) {
            let bounds = view.value(forKey: "bounds") as? CGRect ?? .zero
            for subview in view.value(forKey: "subviews") as? [NSObject] ?? [] {
                let frame = (subview.value(forKey: "frame") as? CGRect ?? .zero).offsetBy(dx: origin.x - bounds.minX, dy: origin.y - bounds.minY)
                let s = scale(subview)
                let name = NSStringFromClass(type(of: subview))
                if abs(s - 1) > 0.001 || name.contains("Cell") {
                    lines.append("\(title) VIEW \(name.suffix(40)) y \(round(frame.minY)) h \(round(frame.height)) scale \(String(format: "%.3f", Double(s)))")
                }
                walk(subview, frame.origin)
            }
        }
        if let window = Screenshots.window() {
            walk(window, .zero)
        }
        return lines
    }

    func layOut() {
        func all(_ view: NSObject) -> [NSObject] {
            [view] + (view.value(forKey: "subviews") as? [NSObject] ?? []).flatMap(all)
        }
        for view in Screenshots.window().map(all) ?? [] {
            view.perform(NSSelectorFromString("setNeedsLayout"))
        }
    }

    func nudge(_ distance: CGFloat) {
        guard let view = Self.scrollViews().last, let bounds = view.value(forKey: "bounds") as? CGRect else {
            return
        }
        view.setValue(NSValue(cgPoint: CGPoint(x: bounds.minX, y: bounds.minY + distance)), forKey: "contentOffset")
    }

    func problems() -> [String] {
        findings.sorted() + reached.filter { !$0.value }.keys.sorted().map { "\($0) can't be brought onto the screen" }
            + overlaps.filter(\.value).keys.sorted().map { "\($0) lie on each other" }
    }

    // Where a page with StartsAtEnd isn't yet.
    func scrollToTop() {
        for view in Self.scrollViews() {
            guard let bounds = view.value(forKey: "bounds") as? CGRect else {
                continue
            }
            let top = -Self.insets(of: view, "adjustedContentInset").top
            if bounds.minY > top + 1 {
                view.setValue(NSValue(cgPoint: CGPoint(x: bounds.minX, y: top)), forKey: "contentOffset")
            }
        }
    }

    // False at the end of the page.
    func scroll() -> Bool {
        let screen = WKInterfaceDevice.current().screenBounds
        let views = Self.scrollViews().filter { view in
            guard let size = view.value(forKey: "contentSize") as? CGSize, let bounds = view.value(forKey: "bounds") as? CGRect else {
                return false
            }
            return Self.end(of: view, size, bounds) > bounds.minY + 1
        }
        guard let view = views.last, let bounds = view.value(forKey: "bounds") as? CGRect, let size = view.value(forKey: "contentSize") as? CGSize else {
            return false
        }
        // Between two tabs SwiftUI draws both blurred.
        let step = view.value(forKey: "pagingEnabled") as? Bool == true ? bounds.height : screen.height * Self.step
        let target = min(bounds.minY + step, Self.end(of: view, size, bounds))
        func move(_ y: CGFloat) {
            view.setValue(NSValue(cgPoint: CGPoint(x: bounds.minX, y: y)), forKey: "contentOffset")
        }
        switch Self.way {
        case "sync":
            for y in [target - 1, target] {
                move(y)
                view.perform(NSSelectorFromString("layoutIfNeeded"))
            }
        case "wait":
            move(target - 1)
            finish = { move(target) }
        default:
            move(target)
        }
        return true
    }

    // Those of a page, not a wheel.
    private static func scrollViews() -> [NSObject] {
        let screen = WKInterfaceDevice.current().screenBounds
        let scrollView: AnyClass = NSClassFromString("UIScrollView")!
        return shownViews().filter { view in
            guard view.isKind(of: scrollView), let bounds = view.value(forKey: "bounds") as? CGRect else {
                return false
            }
            return bounds.width > screen.width * 0.7 && bounds.height > screen.height * 0.6
        }
    }

    private static func end(of view: NSObject, _ size: CGSize, _ bounds: CGRect) -> CGFloat {
        size.height + insets(of: view, "adjustedContentInset").bottom - bounds.height
    }

    private static func insets(of view: NSObject, _ name: String) -> UIEdgeInsets {
        (view.value(forKey: name) as? NSValue)?.uiEdgeInsetsValue ?? .zero
    }

    // Those in the middle of the screen, which the views of the other tabs aren't.
    private static func shownViews() -> [NSObject] {
        let screen = WKInterfaceDevice.current().screenBounds
        func shown(_ view: NSObject, _ origin: CGPoint) -> [NSObject] {
            let bounds = view.value(forKey: "bounds") as? CGRect ?? .zero
            return (view.value(forKey: "subviews") as? [NSObject] ?? []).flatMap { subview -> [NSObject] in
                let frame = (subview.value(forKey: "frame") as? CGRect ?? .zero).offsetBy(dx: origin.x - bounds.minX, dy: origin.y - bounds.minY)
                return (frame.contains(CGPoint(x: screen.midX, y: screen.midY)) ? [subview] : []) + shown(subview, frame.origin)
            }
        }
        return Screenshots.window().map { shown($0, .zero) } ?? []
    }

    // Whether the longest word of the text would fit in the least size, such as not one of a file's path.
    private static func couldBeWhole(_ text: String, _ line: Line) -> Bool {
        let letters = widestWords(in: text).first?.count ?? 0
        let letterWidth = line.rect.width / CGFloat(line.last - line.first + 1)
        // The font's lines are 1.2 times as high as its size.
        return CGFloat(letters) * letterWidth * smallestScale(of: line.rect.height / 1.2) < WKInterfaceDevice.current().screenBounds.width * 0.9
    }
}

// Text.Layout.CharacterIndex tells its number only in its description.
private enum CharacterIndexes {
    static func value(of index: Text.Layout.CharacterIndex) -> Int {
        Int("\(index)".filter(\.isNumber)) ?? 0
    }
}
