import SwiftUI

// The FlowDirection (FlowDirection.cs) of the NavigationStack, which has the theme's, or of a page. Without one, what is around it: in the
// end watchOS' own, for the language that the app runs in.
struct FlowDirectionModifier: ViewModifier {
    let node: UiNode?
    @Environment(\.layoutDirection) private var inherited

    func body(content: Content) -> some View {
        content.environment(\.layoutDirection, node?.flowDirection ?? inherited)
    }
}

private extension UiNode {
    var flowDirection: LayoutDirection? {
        switch attribute("FlowDirection") {
        case nil:
            return nil
        case "LeftToRight":
            return .leftToRight
        case "RightToLeft":
            return .rightToLeft
        case let value?:
            reportUnknownValue(value, of: "FlowDirection", on: type)
            return nil
        }
    }
}
