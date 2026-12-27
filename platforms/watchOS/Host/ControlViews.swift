import os
import SwiftUI

struct ListNodeView: View {
    let node: UiNode
    let store: WatchiousStore

    var body: some View {
        ScrollViewReader { proxy in
            List {
                ListRows(nodes: node.placedChildren, store: store)
            }
            .modifier(ListStyleModifier(style: node.attribute("Style")))
            .modifier(StartsAtEndModifier(node: node, proxy: proxy))
            .modifier(ScrollRequestsModifier(node: node, store: store, proxy: proxy))
            .refreshable {
                hostLog.notice("TOUCHLOG refreshable called")
                try? await Task.sleep(for: .seconds(2))
                hostLog.notice("TOUCHLOG refreshable ended")
            }
            .onScrollPhaseChange { old, new, context in
                hostLog.notice("TOUCHLOG phase \(String(describing: old), privacy: .public) -> \(String(describing: new), privacy: .public) offset \(context.geometry.contentOffset.y, privacy: .public) inset \(context.geometry.contentInsets.top, privacy: .public)")
            }
            .onScrollGeometryChange(for: CGFloat.self) { geometry in
                geometry.contentOffset.y + geometry.contentInsets.top
            } action: { _, new in
                hostLog.notice("TOUCHLOG offset \(new, privacy: .public)")
            }
        }
        .environment(\.watchiousLayoutParent, .column)
        .environment(\.watchiousIsInList, true)
    }
}

private struct ListStyleModifier: ViewModifier {
    let style: String?

    @ViewBuilder
    func body(content: Content) -> some View {
        switch style {
        case nil, "Automatic":
            content
        case "Plain":
            content.listStyle(.plain)
        case "Elliptical":
            content.listStyle(.elliptical)
        case "Carousel":
            content.listStyle(.carousel)
        case let style?:
            content
                .onAppear {
                    reportUnknownValue(style, of: "Style", on: "List")
                }
        }
    }
}

// Also draws SwiftUI's own background: a row that first has none (nil) never shows the changes of a later one.
struct ListRowBackground: View {
    let row: UiNode
    @Environment(\.appTheme) private var theme

    var body: some View {
        // An IconButton and a Slider draw their own shape, and a horizontal ScrollView goes on beyond a row's.
        if row.type == "IconButton" || row.type == "Slider" || (row.type == "HorizontalScrollView" && row.attribute("Background") == nil)
            || (row.type == "Button" && (row.isCompactButton || ButtonLook(of: row) == .plain)) {
            Color.clear
        } else if row.type == "Card" {
            CardBackground(node: row, shape: ContainerRelativeShape())
        } else if row.drawsOwnBackground || row.spansRow, let style = BackgroundStyle(of: row, in: theme) {
            FillView(node: row, style: style, shape: ContainerRelativeShape())
        } else if row.type == "Button", ButtonLook(of: row) == .filled {
            FillView(node: row, style: .color(row.buttonFill(.filled, in: theme)), shape: ContainerRelativeShape())
        } else {
            (theme.surface ?? AppTheme.plainSurface)
                .clipShape(ContainerRelativeShape())
        }
    }
}

private struct WatchiousIsInListKey: EnvironmentKey {
    static let defaultValue = false
}

extension EnvironmentValues {
    // Whether a view is in a List's row, where a Picker is a row that opens its choices.
    var watchiousIsInList: Bool {
        get { self[WatchiousIsInListKey.self] }
        set { self[WatchiousIsInListKey.self] = newValue }
    }
}

struct ProgressViewNode: View {
    let node: UiNode

    var body: some View {
        switch node.attribute("Style") {
        case "Linear":
            progress.progressViewStyle(.linear)
        case "Circular":
            progress.progressViewStyle(.circular)
                // With a Text, SwiftUI writes that below the ring.
                .modifier(TextSizeModifier(isUsed: (node.attribute("Text") ?? "").isEmpty))
        case "Automatic", nil:
            progress
        case let style?:
            progress
                .onAppear {
                    reportUnknownValue(style, of: "Style", on: node.type)
                }
        }
    }

    @ViewBuilder
    private var progress: some View {
        let text = node.attribute("Text") ?? ""
        if let timerInterval = node.timerInterval {
            // Without a label for the current value, SwiftUI writes the time under it.
            ProgressView(timerInterval: timerInterval, countsDown: node.countsDown) {
                if !text.isEmpty {
                    ChangingText(text)
                }
            } currentValueLabel: {
                EmptyView()
            }
        } else if let value = node.attribute("Value").flatMap(Double.init) {
            if text.isEmpty {
                ProgressView(value: value)
            } else {
                ProgressView(value: value) {
                    ChangingText(text)
                }
            }
        } else if text.isEmpty {
            ProgressView()
        } else {
            ProgressView(text)
        }
    }
}

// A ring grows with the text size that the user picked, as a Label in its middle does. SwiftUI's own has one size.
struct TextSizeModifier: ViewModifier {
    let isUsed: Bool
    @ScaledMetric(relativeTo: .body) private var scale: CGFloat = 1

    @ViewBuilder
    func body(content: Content) -> some View {
        if isUsed, scale > 1 {
            ScaledLayout(scale: scale) {
                content
                    .scaleEffect(scale)
            }
        } else {
            content
        }
    }
}

// scaleEffect doesn't change the space that a view takes.
private struct ScaledLayout: Layout {
    let scale: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let size = subviews.first?.sizeThatFits(unscaled(proposal)) ?? .zero
        return CGSize(width: size.width * scale, height: size.height * scale)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: CGPoint(x: bounds.midX, y: bounds.midY), anchor: .center, proposal: unscaled(ProposedViewSize(bounds.size)))
    }

    private func unscaled(_ proposal: ProposedViewSize) -> ProposedViewSize {
        ProposedViewSize(width: proposal.width.map { $0 / scale }, height: proposal.height.map { $0 / scale })
    }
}

struct PickerNode: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousIsInList) private var isInList
    @ScaledMetric(relativeTo: .body) private var wheelHeight: CGFloat = 80

    var body: some View {
        let items = self.items
        let selection = selection(count: items.count)
        let selected = items.isEmpty ? nil : items[selection.wrappedValue]
        let picker = Picker(node.attribute("Text") ?? "", selection: selection) {
            ForEach(items.indices, id: \.self) { index in
                Text(items[index]).tag(index)
            }
        }
        if isInList {
            // SwiftUI's own: a row that opens the choices. A Description takes the place of all its texts, also of the chosen one.
            picker
                .accessibilityValue(Text(selected ?? ""), isEnabled: selected != nil && node.attribute("Description") != nil)
        } else {
            // A wheel the crown turns under its title, as on Wear OS. SwiftUI's wheel shows the title only while it
            // has the crown, and a stack gives it almost no height of its own: the choices were a thin bar.
            VStack(spacing: 2) {
                if let title = node.attribute("Text"), !title.isEmpty {
                    WholeWords(title)
                        // The wheel says it.
                        .accessibilityHidden(true)
                }
                picker
                    .pickerStyle(.wheel)
                    .labelsHidden()
                    .frame(height: node.number("HeightRequest") == nil ? wheelHeight : nil)
            }
        }
    }

    private var items: [String] {
        guard let items = node.attribute("Items"), !items.isEmpty else {
            return []
        }
        return items.components(separatedBy: "\n")
    }

    private func selection(count: Int) -> Binding<Int> {
        Binding(
            get: { min(max(Int(node.attribute("SelectedIndex") ?? "") ?? 0, 0), max(count - 1, 0)) },
            set: { index in
                guard let eventHandlerId = node.eventHandlerId("selected") else {
                    return
                }
                store.dispatch(eventHandlerId, "selected", value: String(index))
            }
        )
    }
}

// C# keeps Value within From and Through.
struct GaugeNode: View {
    let node: UiNode

    var body: some View {
        // A Description takes the place of all its texts, also of the current value's.
        let current = node.attribute("CurrentValueText") ?? ""
        gauge.accessibilityValue(Text(current), isEnabled: !current.isEmpty && node.attribute("Description") != nil)
    }

    @ViewBuilder
    private var gauge: some View {
        let from = number("From") ?? 0
        let through = max(number("Through") ?? 1, from)
        let value = min(max(number("Value") ?? from, from), through)
        let gauge = Gauge(value: value, in: from...through) {
            ChangingText(node.attribute("Text") ?? "")
        } currentValueLabel: {
            optionalText("CurrentValueText")
        } minimumValueLabel: {
            optionalText("MinimumText")
        } maximumValueLabel: {
            optionalText("MaximumText")
        }
        switch node.attribute("Style") {
        case "Circular":
            gauge.gaugeStyle(.accessoryCircular)
                .modifier(TextSizeModifier(isUsed: true))
        case "CircularCapacity":
            // This style leaves the name out when it has a current value to show, also for VoiceOver.
            if let name = node.attribute("Text"), let current = node.attribute("CurrentValueText"), !name.isEmpty, !current.isEmpty {
                gauge.gaugeStyle(.accessoryCircularCapacity).accessibilityElement(children: .ignore)
                    .accessibilityLabel(name)
                    .accessibilityValue(current)
                    .modifier(TextSizeModifier(isUsed: true))
            } else {
                gauge.gaugeStyle(.accessoryCircularCapacity)
                    .modifier(TextSizeModifier(isUsed: true))
            }
        case "Linear":
            gauge.gaugeStyle(.accessoryLinear)
        case "LinearCapacity":
            gauge.gaugeStyle(.linearCapacity)
        case "Automatic", nil:
            gauge
        case let style?:
            gauge
                .onAppear {
                    reportUnknownValue(style, of: "Style", on: node.type)
                }
        }
    }

    @ViewBuilder
    private func optionalText(_ attribute: String) -> some View {
        if let text = node.attribute(attribute), !text.isEmpty {
            ChangingText(text)
        }
    }

    private func number(_ name: String) -> Double? {
        node.attribute(name).flatMap(Double.init)
    }
}

// A system icon, or an app image, which Watchious.Sdk copies into the app bundle under its file name.
struct ImageNode: View {
    let node: UiNode
    @Environment(\.appTheme) private var theme
    @Environment(\.redactionReasons) private var redactionReasons

    var body: some View {
        if let symbolName = node.symbolName {
            SymbolImage(
                name: symbolName,
                isResizable: node.number("WidthRequest") != nil || node.number("HeightRequest") != nil,
                tint: node.tintColor(in: theme))
        } else if let source = node.attribute("Source"), PictureSource.isAddress(source) {
            LoadedPictureView(node: node, address: source)
        } else if let picture = node.appPicture("Source") ?? node.appPicture("Placeholder") {
            PictureView(node: node, picture: picture)
        } else if redactionReasons.contains(.placeholder) {
            PictureRoom(node: node)
        }
    }
}

extension UiNode {
    // AppleSymbol names any SF Symbol and wins over Icon, the shared set, which stands in when this watchOS doesn't have
    // that symbol (one of a newer watchOS, say). An Icon value this host doesn't map shows as a missing symbol.
    var symbolName: String? {
        let own = attribute("AppleSymbol").flatMap { $0.isEmpty ? nil : $0 }
        let shared = attribute("Icon").flatMap { $0.isEmpty ? nil : (watchiousSymbols[$0] ?? $0) }
        if let own, UIImage(systemName: own) != nil || shared == nil {
            return own
        }
        return shared
    }
}

// An SF Symbol, sized to the text around it, or to the space there is. A name watchOS doesn't have is logged, and shows as a warning
// in a debug build.
struct SymbolImage: View {
    let name: String
    var isResizable = false
    var tint: Color?
    @Environment(\.appTheme) private var theme

    var body: some View {
        if UIImage(systemName: name) == nil {
            missing
        } else if let tint {
            symbol.foregroundStyle(tint)
        } else {
            symbol
        }
    }

    @ViewBuilder
    private var symbol: some View {
        if isResizable {
            Image(systemName: name)
                .resizable()
                .scaledToFit()
        } else {
            Image(systemName: name)
        }
    }

    // Logged when it appears, not on each redraw.
    @ViewBuilder
    private var missing: some View {
        #if DEBUG
        Text("⚠️ \(name)")
            .font(.caption2)
            .foregroundStyle(theme.color("Error") ?? .red)
            .onAppear(perform: logMissing)
        #else
        Color.clear
            .frame(width: 0, height: 0)
            .onAppear(perform: logMissing)
        #endif
    }

    private func logMissing() {
        hostLog.warning("Unknown SF Symbol \(name, privacy: .public)")
    }
}

extension View {
    // Without a description, VoiceOver keeps reading what it reads for the image itself, such as an SF Symbol's name.
    @ViewBuilder
    func accessibilityLabel(ifSet text: String?) -> some View {
        if let text, !text.isEmpty {
            accessibilityLabel(text)
        } else {
            self
        }
    }
}

// Watchious's shared icons (Watchious.Controls.Icon) as SF Symbols.
let watchiousSymbols: [String: String] = [
    "Heart": "heart.fill",
    "Star": "star.fill",
    "Bell": "bell.fill",
    "Home": "house.fill",
    "Person": "person.fill",
    "Settings": "gearshape.fill",
    "Info": "info.circle.fill",
    "Warning": "exclamationmark.triangle.fill",
    "Search": "magnifyingglass",
    "Lock": "lock.fill",
    "Plus": "plus",
    "Minus": "minus",
    "Checkmark": "checkmark",
    "Close": "xmark",
    "Edit": "pencil",
    "Delete": "trash.fill",
    "Refresh": "arrow.clockwise",
    "Share": "square.and.arrow.up",
    "ChevronLeft": "chevron.left",
    "ChevronRight": "chevron.right",
    "ChevronUp": "chevron.up",
    "ChevronDown": "chevron.down",
    "ChevronBackward": "chevron.backward",
    "ChevronForward": "chevron.forward",
    "Play": "play.fill",
    "Pause": "pause.fill",
    "Stop": "stop.fill",
    "Microphone": "mic.fill",
    "Speaker": "speaker.wave.2.fill",
    "Music": "music.note",
    "Phone": "phone.fill",
    "Message": "message.fill",
    "Location": "mappin.and.ellipse",
    "Calendar": "calendar",
    "Clock": "clock.fill",
    "Timer": "timer",
    "Alarm": "alarm.fill",
    "Run": "figure.run",
    "Walk": "figure.walk",
    "Bike": "figure.outdoor.cycle",
    "Swim": "figure.pool.swim",
    "Dumbbell": "dumbbell.fill",
    "Flame": "flame.fill",
    "Bolt": "bolt.fill",
    "Drop": "drop.fill",
    "Moon": "moon.fill",
    "Sun": "sun.max.fill",
    "Battery": "battery.100",
    "Wifi": "wifi",
    "List": "list.bullet",
]
