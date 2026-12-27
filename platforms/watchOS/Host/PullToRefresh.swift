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
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.redactionReasons) private var redactionReasons
    @Environment(\.canMove) private var canMove

    var body: some View {
        let refreshes = node.attribute("Refreshes") ?? "0"
        let isRefreshing = node.attribute("IsRefreshing") == "true" || refreshesBefore == refreshes
        let isPullable = node.events["refreshing"] != nil && isEnabled && !redactionReasons.contains(.placeholder)
        let list = List {
            if showsSpinner {
                ProgressView()
                    .frame(maxWidth: .infinity)
                    .listRowBackground(Color.clear)
            }
            rows
        }
        Group {
            if node.events["refreshing"] == nil {
                list
            } else {
                // The crown scrolls beyond the top too, so a pull needs a finger. Every other gesture on the list that hears one from the start
                // keeps it from scrolling, and its rows from being tapped (TouchTests.swift).
                list.onLongPressGesture(minimumDuration: 100, maximumDistance: 1000, perform: {}, onPressingChanged: { pull.touch($0) })
            }
        }
        .onScrollGeometryChange(for: CGFloat.self) { geometry in
            // Further down nothing changes.
            min(geometry.contentOffset.y + geometry.contentInsets.top, 2)
        } action: { _, offset in
            if pull.scroll(to: offset, isPullable: isPullable && !isRefreshing), let eventHandlerId = node.events["refreshing"] {
                refreshesBefore = refreshes
                store.dispatch(eventHandlerId, "refreshing", value: nil)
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
    // The gesture ends as soon as the list scrolls with the finger, which may be a moment before the rows move.
    private static let handover = Duration.milliseconds(300)

    private(set) var distance: CGFloat = 0
    private(set) var isAtTop = true
    @ObservationIgnored private var isTouched = false
    @ObservationIgnored private var touchedUntil: ContinuousClock.Instant?
    // Not the end of a fling from further down.
    @ObservationIgnored private var beganAtTop = false
    @ObservationIgnored private var isPulled = false

    func touch(_ isTouched: Bool) {
        self.isTouched = isTouched
        if isTouched {
            beganAtTop = isAtTop
        } else {
            touchedUntil = .now
        }
    }

    // Whether the finger has now gone far enough, which each touch does only once.
    func scroll(to offset: CGFloat, isPullable: Bool) -> Bool {
        // A view that reads one of these is updated each time it is set.
        if isAtTop != (offset <= 1) {
            isAtTop.toggle()
        }
        if offset > -1 {
            isPulled = false
        } else if beganAtTop, isTouched || touchedUntil.map({ $0.duration(to: .now) < Self.handover }) == true {
            isPulled = true
        }
        let pulled = isPulled && isPullable ? -offset : 0
        let isFarEnough = pulled >= Self.length
        if isFarEnough {
            isPulled = false
            beganAtTop = false
        }
        let shown = isFarEnough ? 0 : pulled
        if distance != shown {
            distance = shown
        }
        return isFarEnough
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
