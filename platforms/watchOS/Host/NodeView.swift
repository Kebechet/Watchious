import os
import SwiftUI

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
            .transition(node.transition)
    }

    @ViewBuilder
    private var control: some View {
        switch node.type {
        case "NavigationStack":
            NavigationStackView(node: node, store: store)
        case "ScrollView":
            ScrollView {
                children
                    .containerPadding(node)
                    .scenePadding(.horizontal)
            }
            .environment(\.watchiousLayoutParent, .column)
            .environment(\.watchiousPageHeight, .unlimited)
        case "VStack":
            StackLayout(spacing: spacing, fillsWidth: node.stackFillsWidth(in: parent)) {
                children
            }
            .containerPadding(node)
            .environment(\.watchiousLayoutParent, .stack)
        // A GridRow is a row of its own only outside a Grid.
        case "HStack", "GridRow":
            // A child's VerticalOptions places it within the row's height: its frame takes the height, and the row
            // keeps the height of its tallest child.
            let hasSpacer = node.children.contains { $0.type == "Spacer" }
            let hasOwnHeight = !node.fillsHeight && node.children.contains { $0.hasVerticalOptions }
            HStack(spacing: spacing) {
                ForEach(node.placedChildren) { child in
                    if child.type == "Spacer" {
                        NodeView(node: child, store: store)
                    } else {
                        // A Spacer takes what the others leave, so none of them stretches.
                        IdealWidthLayout(isEnabled: hasSpacer && stretchingTypes.contains(child.type) && child.type != "TextField" && child.type != "Editor") {
                            NodeView(node: child, store: store)
                        }
                        .transition(child.transition)
                    }
                }
            }
            .fixedSize(horizontal: false, vertical: hasOwnHeight)
            .transformEnvironment(\.watchiousPageHeight) { pageHeight in
                // It is never asked again with the height that the page has for it, so a picture in it can't start with its least height.
                if hasOwnHeight, pageHeight == .fitting {
                    pageHeight = .scrolling
                }
            }
            .containerPadding(node)
            .environment(\.watchiousLayoutParent, .row)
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
        case "ProgressView":
            ProgressViewNode(node: node)
        case "Picker":
            PickerNode(node: node, store: store)
        case "TextField", "Editor":
            TextFieldNode(node: node, store: store)
        case "Slider":
            SliderNode(node: node, store: store)
        case "Stepper":
            StepperNode(node: node, store: store)
        case "NativeView":
            NativeViewNode(node: node, store: store)
        case "DigitalCrownRotation":
            DigitalCrownRotationNode(node: node, store: store)
        case "Gauge":
            GaugeNode(node: node)
        // The page's toolbar shows its items (Toolbar.swift), and a List's row its actions (SwipeActions.swift). Wear OS's own controls (the Wear
        // namespace in C#) have no place on watchOS.
        case "ToolbarItem", "LeftItems", "RightItems":
            EmptyView()
        case let type where type.hasPrefix("Wear."):
            EmptyView()
        case "Toggle":
            ToggleNode(node: node, isOn: isOnBinding)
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
