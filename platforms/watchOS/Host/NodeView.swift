import os
import SwiftUI
import WatchKit

@MainActor
enum FrameProbe {
    static var frames: [UInt32: (UiNode, CGRect)] = [:]

    static func describe() -> String {
        var lines = ""
        func number(_ value: CGFloat) -> String { String(format: "%.2f", value) }
        func add(_ node: UiNode, _ depth: Int) {
            if let (_, frame) = frames[node.id] {
                let text = (node.attributes["Text"] ?? node.attributes["Title"] ?? node.attributes["Icon"] ?? node.joinedText).replacingOccurrences(of: "\n", with: " ")
                lines += "\(depth)|\(node.type)|\(text)|\(number(frame.minX))|\(number(frame.minY))|\(number(frame.width))|\(number(frame.height))\n"
            }
            node.children.forEach { add($0, depth + 1) }
        }
        if let stack = WatchiousStore.shared.navigationStack {
            add(stack, 0)
        }
        return lines
    }
}

struct NodeView: View {
    let node: UiNode
    let store: WatchiousStore
    @Environment(\.watchiousLayoutParent) private var parent
    @Environment(\.redactionReasons) private var redactionReasons

    var body: some View {
        if node.type == "Spacer" {
            // Without a View's properties, in which SwiftUI's stacks don't see it.
            SpacerNode(node: node)
                .modifier(SpacerPlaceModifier(node: node))
        } else {
            view
        }
    }

    private var view: some View {
        control
            .modifier(AdaptingHeightModifier(isUsed: node.isPicture))
            .modifier(LookModifier(node: node))
            .animatesChildren(node.movingChildren)
            .modifier(ViewPropertiesModifier(node: node, store: store))
            .modifier(LayoutOptionsModifier(node: node))
            .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .global) }, action: { FrameProbe.frames[node.id] = (node, $0) })
            .transition(node.transition)
    }

    @ViewBuilder
    private var control: some View {
        switch node.type {
        case "NavigationStack":
            NavigationStackView(node: node, store: store)
        case "ScrollView":
            ScrollViewNode(node: node, store: store)
                .environment(\.watchiousLayoutParent, .column)
                .environment(\.watchiousPageHeight, .unlimited)
        case "HorizontalScrollView":
            HorizontalScrollNode(node: node, store: store)
        case "VStack":
            StackLayout(spacing: spacing, fillsWidth: node.stackFillsWidth(in: parent)) {
                children
            }
            .containerPadding(node)
            .environment(\.watchiousLayoutParent, .stack)
        // A GridRow is a row of its own only outside a Grid.
        case "HStack", "GridRow":
            HStackNode(node: node, store: store)
        case "ZStack":
            ZStackNode(node: node, store: store)
        case "Grid":
            GridNode(node: node, store: store)
        case "ViewThatFits":
            ViewThatFitsNode(node: node, store: store)
        case "Label":
            LabelNode(node: node)
        case "Button", "NavigationLink", "IconButton":
            ButtonNode(node: node) {
                dispatch("click")
            }
        case "List":
            ListNodeView(node: node, store: store)
        // It shows its Tabs.
        case "TabView":
            TabViewNode(node: node, store: store)
        // In a List its rows are the List's (ListRows).
        case "Section":
            StackLayout(spacing: nil, fillsWidth: true) {
                children
            }
            .environment(\.watchiousLayoutParent, .stack)
        case "SectionHeader", "SectionFooter":
            SectionPartView(node: node, store: store)
        // In a List its rows are the List's (VirtualRows).
        case "Virtualize":
            VirtualizeNode(node: node, store: store)
        // Of an item or a row with several controls.
        case "VirtualizeItem", "SwipeView":
            StackLayout(spacing: nil, fillsWidth: true) {
                children
            }
            .environment(\.watchiousLayoutParent, .stack)
        case "Card":
            CardNode(node: node, store: store) {
                dispatch("click")
            }
        case "LabeledContent":
            LabeledContentNode(node: node, store: store)
        case "Image":
            ImageNode(node: node)
        case "Shape":
            ShapeNode(node: node)
        case "GraphicsView":
            DrawingNode(node: node)
        case "Chart":
            ChartNode(node: node)
        case "ProgressView":
            ProgressViewNode(node: node)
        case "Picker":
            PickerNode(node: node, store: store)
        case "DatePicker", "TimePicker":
            DateOrTimePickerNode(node: node, store: store)
        case "DurationPicker":
            DurationPickerNode(node: node, store: store)
        case "PickerGroup":
            PickerGroupNode(node: node, store: store)
        case "TextField", "Editor":
            TextFieldNode(node: node, store: store)
        case "Slider":
            SliderNode(node: node, store: store)
        case "Stepper":
            StepperNode(node: node, store: store)
        case "NativeView":
            NativeViewNode(node: node, store: store)
        case "Apple.NowPlayingView":
            NowPlayingView()
        case "DigitalCrownRotation":
            DigitalCrownRotationNode(node: node, store: store)
        case "Gauge":
            GaugeNode(node: node)
        // The page's toolbar shows its items (Toolbar.swift), a List's row its actions (SwipeActions.swift), and a NativeView its parts
        // (WatchiousNativeViews.swift). Wear OS's own controls (the Wear namespace in C#) have no place on watchOS.
        case "ToolbarItem", "LeftItems", "RightItems", "NativePart":
            EmptyView()
        case let type where type.hasPrefix("Wear."):
            EmptyView()
        case "Toggle":
            ToggleNode(node: node, isOn: isOnBinding)
        case "CheckBox", "RadioButton":
            ChoiceNode(node: node) {
                dispatch("click")
            } onToggled: { isChecked in
                dispatch("toggled", value: isChecked ? "true" : "false")
            }
        case UiNode.textType:
            WholeWords(node.text ?? "")
        default:
            UnknownNodeView(node: node, name: node.type, store: store)
        }
    }

    private var children: some View {
        // The node id keeps a view's identity (state, animations) when siblings are inserted, removed or moved.
        ForEach(node.placedChildren) { child in
            NodeView(node: child, store: store)
        }
    }

    // Nil leaves the spacing to SwiftUI, like a VStack without spacing.
    private var spacing: CGFloat? {
        node.attribute("Spacing").flatMap(Double.init).map { CGFloat($0) }
    }

    private var isOnBinding: Binding<Bool> {
        Binding(
            get: { node.attribute("IsOn") == "true" },
            set: { isOn in dispatch("toggled", value: isOn ? "true" : "false") }
        )
    }

    private func dispatch(_ eventName: String, value: String? = nil) {
        guard !node.isPlaceholder, !redactionReasons.contains(.placeholder), let eventHandlerId = node.eventHandlerId(eventName) else {
            return
        }
        store.dispatch(eventHandlerId, eventName, value: value)
    }
}

// A name or value this host doesn't know means it and the C# controls don't match
// (https://github.com/Kebechet/Watchious/issues/3). An unknown value is only logged, and the control uses its default;
// an unknown control is shown as a warning in a debug build (UnknownNodeView).
func reportUnknownValue(_ value: String, of attribute: String, on type: String) {
    hostLog.warning("Unknown \(attribute, privacy: .public) value \(value, privacy: .public) on \(type, privacy: .public)")
}

// A control this host has no view for: a misspelled element in the Razor markup, a control that C# has and this host
// doesn't yet, or a NativeView that nothing registered. Its children are still shown; a debug build also shows a warning in its place.
struct UnknownNodeView: View {
    let node: UiNode
    let name: String
    let store: WatchiousStore

    var body: some View {
        VStack {
            #if DEBUG
            Text("⚠️ \(name)")
                .font(.caption)
                .foregroundStyle(.orange)
            #endif
            ForEach(node.placedChildren) { child in
                NodeView(node: child, store: store)
            }
        }
        .environment(\.watchiousLayoutParent, .column)
        .onAppear {
            hostLog.warning("Unknown control \(name, privacy: .public): this host has no view for it")
        }
    }
}
