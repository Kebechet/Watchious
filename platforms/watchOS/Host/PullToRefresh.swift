import SwiftUI

// A List that the user pulls down at its top to load its rows again (Refreshing in List.cs). SwiftUI's own refreshable is never called on an
// Apple Watch: https://developer.apple.com/forums/thread/706857. As with that one on an iPhone, the rows load as soon as the finger has gone
// far enough, and a spinner stays above them until C# has them.
struct RefreshableList<Rows: View>: View {
    let node: UiNode
    let store: WatchiousStore
    @ViewBuilder let rows: Rows
    @State private var pull = Pull()
    // How many times C# had loaded the rows when the user pulled. It has done so again once it sends another number.
    @State private var refreshesBefore: String?
    @State private var showsSpinner = false
    @GestureState private var isTouched = false
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.redactionReasons) private var redactionReasons
    @Environment(\.canMove) private var canMove

    var body: some View {
        let refreshes = node.attribute("Refreshes") ?? "0"
        let isRefreshing = node.attribute("IsRefreshing") == "true" || refreshesBefore == refreshes
        let isPullable = node.events["refreshing"] != nil && isEnabled && !redactionReasons.contains(.placeholder)
        List {
            if showsSpinner {
                ProgressView()
                    .frame(maxWidth: .infinity)
                    .listRowBackground(Color.clear)
            }
            rows.modifier(PullRowVariant())
        }
        // The crown scrolls beyond the top too.
        .modifier(PullVariant())
        .onScrollPhaseChange { old, new, context in hostLog.notice("TOUCHLOG phase \(String(describing: old), privacy: .public) \(String(describing: new), privacy: .public)") }
        .onChange(of: isTouched) { _, isTouched in
            hostLog.notice("TOUCHLOG touched \(isTouched, privacy: .public)")
            pull.isTouched = isTouched
        }
        .onScrollGeometryChange(for: CGFloat.self) { geometry in
            geometry.contentOffset.y + geometry.contentInsets.top
        } action: { _, offset in
            if offset <= 1 { hostLog.notice("TOUCHLOG offset \(offset, privacy: .public)") }
            if pull.scroll(to: offset, isPullable: isPullable && !isRefreshing), let eventHandlerId = node.events["refreshing"] {
                hostLog.notice("TOUCHLOG load")
                _ = eventHandlerId
            }
        }
        // Above rows further down it would only move them.
        .onChange(of: isRefreshing && pull.isAtTop, initial: true) { _, isSeen in
            showsSpinner = isSeen || showsSpinner
        }
        .onChange(of: isRefreshing) {
            showsSpinner = isRefreshing && pull.isAtTop
        }
        .animation(canMove ? .default : nil, value: showsSpinner)
        .overlay(alignment: .top) {
            PullIndicator(pull: pull)
        }
    }
}

@MainActor
@Observable
private final class Pull {
    // Of the rows. The finger goes about twice as far.
    static let length: CGFloat = 32

    private(set) var distance: CGFloat = 0
    private(set) var isAtTop = true
    @ObservationIgnored var isTouched = false
    @ObservationIgnored private var hasLoaded = false

    // Whether the finger has gone far enough. Only once, until the rows are back in their place.
    func scroll(to offset: CGFloat, isPullable: Bool) -> Bool {
        // A view that reads one of these is updated each time it is set.
        if isAtTop != (offset <= 1) {
            isAtTop.toggle()
        }
        hasLoaded = hasLoaded && offset < 0
        let pulled = isPullable && !hasLoaded ? max(-offset, 0) : 0
        hasLoaded = hasLoaded || (isTouched && pulled >= Self.length)
        let shown = hasLoaded ? 0 : pulled
        if distance != shown {
            distance = shown
        }
        return hasLoaded && pulled > 0
    }
}

// In the gap above the rows.
private struct PullIndicator: View {
    let pull: Pull

    var body: some View {
        if pull.distance > 0 {
            let share = min(pull.distance / Pull.length, 1)
            Circle()
                .trim(from: 0, to: share)
                .stroke(Color.secondary, style: StrokeStyle(lineWidth: 3, lineCap: .round))
                .rotationEffect(.degrees(-90))
                .frame(width: 18, height: 18)
                .opacity(share)
                .frame(height: pull.distance)
                .allowsHitTesting(false)
                .accessibilityHidden(true)
        }
    }
}

let pullVariant = ProcessInfo.processInfo.arguments.first { $0.hasPrefix("--pull-variant=") }.flatMap { Int($0.dropFirst(15)) } ?? 0

private func seen(_ what: String) {
    hostLog.notice("TOUCHLOG seen \(what, privacy: .public)")
}

private struct PullVariant: ViewModifier {
    @ViewBuilder
    func body(content: Content) -> some View {
        switch pullVariant {
        case 1:
            content.onLongPressGesture(minimumDuration: 100, maximumDistance: 1000, perform: {}, onPressingChanged: { seen("pressing \($0)") })
        case 2:
            content.simultaneousGesture(SpatialEventGesture().onChanged { seen("events \($0.count)") }.onEnded { seen("events ended \($0.count)") })
        case 3:
            content.simultaneousGesture(DragGesture(minimumDistance: 20).onChanged { seen("drag \($0.translation.height)") }.onEnded { seen("drag ended \($0.translation.height)") })
        case 4:
            content.gesture(DragGesture(minimumDistance: 0).onChanged { seen("drag \($0.translation.height)") }.onEnded { seen("drag ended \($0.translation.height)") })
        case 6:
            content.scrollTargetBehavior(LoggedBehavior())
        case 7:
            content.simultaneousGesture(LongPressGesture(minimumDuration: 0, maximumDistance: 1000).onEnded { seen("down \($0)") })
        case 8:
            content.simultaneousGesture(LongPressGesture(minimumDuration: 0.001).onEnded { seen("down \($0)") })
        case 9:
            content.simultaneousGesture(DragGesture(minimumDistance: 0).onChanged { seen("drag \($0.translation.height)") }, including: .gesture)
        case 10:
            content.simultaneousGesture(LongPressGesture(minimumDuration: 100, maximumDistance: 1000).onChanged { seen("pressed \($0)") })
        default:
            content
        }
    }
}

struct PullRowVariant: ViewModifier {
    @ViewBuilder
    func body(content: Content) -> some View {
        switch pullVariant {
        case 5:
            content.simultaneousGesture(DragGesture(minimumDistance: 0).onChanged { seen("row drag \($0.translation.height)") }.onEnded { seen("row drag ended \($0.translation.height)") })
        case 11:
            content.simultaneousGesture(LongPressGesture(minimumDuration: 0).onEnded { seen("row down \($0)") })
        case 12:
            content.simultaneousGesture(LongPressGesture(minimumDuration: 100, maximumDistance: 1000).onChanged { seen("row pressed \($0)") })
        default:
            content
        }
    }
}

private struct LoggedBehavior: ScrollTargetBehavior {
    func updateTarget(_ target: inout ScrollTarget, context: TargetContext) {
        let y = context.originalTarget.rect.minY
        let velocity = context.velocity.dy
        seen("target \(y) velocity \(velocity)")
    }
}
