import Foundation

// What C# wants a List, a ScrollView or a page to scroll to (ScrollRequests.cs), such as "3 true Row 12 Center" in the ScrollTo of a List or
// "3 true Center" in the ScrollIntoView of a control.
struct ScrollRequest {
    static let names: Set<String> = ["ScrollTo", "ScrollIntoView"]

    // The List, ScrollView or Virtualize with the ScrollTo, or the control with the ScrollIntoView.
    let node: UiNode
    let name: String
    let number: String
    let isAnimated: Bool
    // MakeVisible, Start, Center or End.
    let position: String
    // Of a ScrollTo: Start, End, Row or Item.
    let part: String?
    // Of a Row, or the id of an Item.
    let index: Int?

    init?(of node: UiNode, _ name: String) {
        let parts = (node.attribute(name) ?? "").split(separator: " ").map(String.init)
        guard parts.count >= 3 else {
            return nil
        }
        self.node = node
        self.name = name
        number = parts[0]
        isAnimated = parts[1] == "true"
        position = parts[parts.count - 1]
        part = name == "ScrollTo" ? parts[2] : nil
        index = parts.count > 3 ? Int(parts[3]) : nil
    }

    var key: String {
        "\(node.id) \(name) \(number)"
    }

    var answerName: String {
        name == "ScrollTo" ? "scrolledto" : "scrolledintoview"
    }

    // What scrolls: a List or ScrollView, or the page or tab around a control that is in neither.
    var container: UiNode? {
        var container = name == "ScrollTo" ? node : node.parent
        while let around = container, !["List", "ScrollView", "Tab", "Page"].contains(around.type) {
            container = around.parent
        }
        return container
    }
}
