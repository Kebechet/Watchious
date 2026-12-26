import SwiftUI
import WatchKit

// How a page without a List, ScrollView or TabView, or such a tab, shows what is in it: as it is where that fits, otherwise in a
// ScrollView, on a small watch, with the largest text of its settings or in a language with longer words. The Wear OS host does the
// same (PageHeight.kt).
enum PageHeight {
    // In a List, ScrollView or Grid, whose height has no end.
    case unlimited
    // SwiftUI asks the content without a height how high it is, to see whether it fits.
    case fitting
    case scrolling
}

private struct PageHeightKey: EnvironmentKey {
    static let defaultValue = PageHeight.unlimited
}

extension EnvironmentValues {
    var watchiousPageHeight: PageHeight {
        get { self[PageHeightKey.self] }
        set { self[PageHeightKey.self] = newValue }
    }
}

// For a control that is as high as there is space for: it gets smaller before the page scrolls, down to `least`.
struct AdaptingHeightModifier: ViewModifier {
    let isUsed: Bool
    var least: CGFloat = 48
    @Environment(\.watchiousPageHeight) private var pageHeight

    @ViewBuilder
    func body(content: Content) -> some View {
        if isUsed, pageHeight != .unlimited {
            AdaptingHeightLayout(least: pageHeight == .fitting ? least : nil) {
                content
            }
        } else {
            content
        }
    }
}

private struct AdaptingHeightLayout: Layout {
    // Nil where the page scrolls.
    let least: CGFloat?

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard let subview = subviews.first else {
            return .zero
        }
        guard proposal.height == nil, let width = proposal.width else {
            return subview.sizeThatFits(proposal)
        }
        // A part of the screen, so that the user sees that there is more.
        let highest = subview.sizeThatFits(ProposedViewSize(width: width, height: WKInterfaceDevice.current().screenBounds.height * 0.6))
        guard let least else {
            return highest
        }
        let lowest = subview.sizeThatFits(ProposedViewSize(width: width, height: 0))
        return CGSize(width: highest.width, height: max(lowest.height, min(highest.height, least)))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: bounds.origin, proposal: ProposedViewSize(bounds.size))
    }
}

// Not lower than its texts need, whatever height it is offered.
struct WholeHeightLayout: Layout {
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard let subview = subviews.first else {
            return .zero
        }
        let whole = subview.sizeThatFits(ProposedViewSize(width: proposal.width, height: nil))
        return (proposal.height ?? 0) > whole.height ? subview.sizeThatFits(proposal) : whole
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: bounds.origin, proposal: ProposedViewSize(bounds.size))
    }
}
