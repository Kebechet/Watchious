import SwiftUI
import WatchKit

// An Image's picture (Image.cs) in its area.
struct PictureView: View {
    let node: UiNode
    let picture: UIImage
    @Environment(\.appTheme) private var theme
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        PictureLayout(picture: picture.size, requested: RequestedSize(of: node), fillsWidth: node.isPictureAcrossWidth(in: parent)) {
            if let tint = node.tintColor(in: theme) {
                content(Image(uiImage: picture).renderingMode(.template))
                    .foregroundStyle(tint)
            } else {
                content(Image(uiImage: picture))
            }
        }
        .clipped()
        // What is cut off would still take the taps of what is under it.
        .contentShape(Rectangle())
    }

    @ViewBuilder
    private func content(_ image: Image) -> some View {
        switch node.attribute("Aspect") {
        case nil, "AspectFit":
            image.resizable().scaledToFit()
        case "AspectFill":
            image.resizable().scaledToFill()
        case "Fill":
            image.resizable()
        case "Center":
            image
        case let aspect?:
            image.resizable().scaledToFit()
                .onAppear { reportUnknownValue(aspect, of: "Aspect", on: node.type) }
        }
    }
}

// A picture that the page has as bytes, or one from the web, which is nil until it is loaded.
struct PictureLoader<Content: View>: View {
    let source: PictureSource
    // SwiftUI doesn't run the task of an EmptyView.
    @ViewBuilder let content: (UIImage?) -> Content
    @State private var loaded: Loaded?
    @Environment(\.scenePhase) private var scenePhase

    private struct Loaded {
        let source: PictureSource
        let picture: UIImage
    }

    private struct Attempt: Equatable {
        let source: PictureSource
        let isActive: Bool
    }

    var body: some View {
        if source.isInPage {
            content(ImageLoader.shared.decodedPicture(source))
        } else {
            content(loaded?.source == source ? loaded?.picture : ImageLoader.shared.loadedPicture(source))
                // Again when the app comes back: a watch is often without a connection for a while.
                .task(id: Attempt(source: source, isActive: scenePhase == .active)) {
                    if loaded?.source != source, let picture = await ImageLoader.shared.load(source) {
                        loaded = Loaded(source: source, picture: picture)
                    }
                }
        }
    }
}

// An Image's, with its Placeholder until it is loaded.
struct LoadedPictureView: View {
    let node: UiNode
    let address: String
    @Environment(\.watchiousLayoutParent) private var parent
    @Environment(\.displayScale) private var displayScale

    var body: some View {
        PictureLoader(source: source) { picture in
            content(picture)
        }
    }

    @ViewBuilder
    private func content(_ loaded: UIImage?) -> some View {
        if let picture = loaded ?? node.appPicture("Placeholder") {
            PictureView(node: node, picture: picture)
        } else if !source.isInPage {
            PictureRoom(node: node)
        }
    }

    private var source: PictureSource {
        let screen = WKInterfaceDevice.current().screenBounds.size
        let requested = RequestedSize(of: node)
        return PictureSource(
            address: address, width: requested.width ?? (node.isPictureAcrossWidth(in: parent) ? screen.width : nil), height: requested.height,
            aspect: node.attribute("Aspect"), screen: screen, displayScale: displayScale)
    }
}

// The room of a picture that isn't there yet, as far as the page gives it, so that nothing moves when it arrives.
struct PictureRoom: View {
    let node: UiNode
    @Environment(\.watchiousLayoutParent) private var parent
    @Environment(\.redactionReasons) private var redactionReasons

    var body: some View {
        let requested = RequestedSize(of: node)
        let width = node.isPictureAcrossWidth(in: parent) ? .infinity : requested.width ?? 0
        ZStack {
            Color.clear
            if redactionReasons.contains(.placeholder) {
                PlaceholderBlock()
            }
        }
        .frame(maxWidth: width, maxHeight: requested.height ?? 0)
    }
}

extension UiNode {
    // UIImage(named:) finds a PNG by its name alone; a JPEG needs its extension.
    func appPicture(_ name: String) -> UIImage? {
        attribute(name).flatMap { UIImage(named: $0) ?? UIImage(named: $0 + ".jpg") }
    }

    fileprivate func isPictureAcrossWidth(in parent: LayoutParent) -> Bool {
        parent != .row && layoutOption("HorizontalOptions") == .fill
    }

    func tintColor(in theme: AppTheme) -> Color? {
        attribute("TintColor").flatMap { theme.color(Substring($0)) }
    }
}

// The picture's own size, or less where there is less room. When one side is given, the other one follows the picture's proportions.
private struct PictureLayout: Layout {
    let picture: CGSize
    let requested: RequestedSize
    let fillsWidth: Bool

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard picture.width > 0, picture.height > 0 else {
            return .zero
        }
        let space = proposal.replacingUnspecifiedDimensions(by: CGSize(width: CGFloat.infinity, height: CGFloat.infinity))
        // RequestedSizeLayout offers what is requested, within the space there is.
        let width = requested.width != nil || (fillsWidth && space.width != .infinity) ? space.width : nil
        let height = requested.height != nil ? space.height : nil
        var size: CGSize
        switch (width, height) {
        case let (width?, height?):
            size = CGSize(width: width, height: height)
        case let (width?, nil):
            size = CGSize(width: width, height: width * picture.height / picture.width)
        case let (nil, height?):
            size = CGSize(width: height * picture.width / picture.height, height: height)
        case (nil, nil):
            let scale = min(1, space.width / picture.width, space.height / picture.height)
            size = CGSize(width: picture.width * scale, height: picture.height * scale)
        }
        size.width = min(max(size.width, requested.minimumWidth), space.width)
        size.height = min(max(size.height, requested.minimumHeight), space.height)
        return size
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(at: CGPoint(x: bounds.midX, y: bounds.midY), anchor: .center, proposal: ProposedViewSize(bounds.size))
    }
}
