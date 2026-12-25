import SwiftUI

// An app's image (Image.cs), from its bundle.
struct PictureView: View {
    let node: UiNode
    let picture: UIImage
    @Environment(\.appTheme) private var theme
    @Environment(\.watchiousLayoutParent) private var parent

    var body: some View {
        let fillsWidth = parent != .row && node.layoutOption("HorizontalOptions") == .fill
        PictureLayout(picture: picture.size, requested: RequestedSize(of: node), fillsWidth: fillsWidth) {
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

extension UiNode {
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
