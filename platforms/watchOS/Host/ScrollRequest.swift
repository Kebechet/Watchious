import Foundation

// What C# wants a List, a ScrollView or a page to scroll to (ScrollRequests.cs), such as "3 true Row 12 Center" in the ScrollTo of a List or
// "3 true Center" in the ScrollIntoView of a control.
struct ScrollRequest {
    static let names: Set<String> = ["ScrollTo", "ScrollIntoView"]
    private static let containers: Set<String> = ["List", "ScrollView", "HorizontalScrollView", "Tab", "Page"]

    // The List, ScrollView or Virtualize with the ScrollTo, or the control with the ScrollIntoView.
    let node: UiNode
    let name: String
    let number: String
    let isAnimated: Bool
    // MakeVisible, Start, Center or End.
    private(set) var position: String
    // Of a ScrollTo: Start, End, Row or Item.
    private(set) var part: String?
    // Of a Row, or the id of an Item.
    let index: Int?
    // What has to be on the screen: the node, or the horizontal ScrollView it is in, for what is around that.
    private(set) var control: UiNode
    private let open = Open()

    // How many still scroll for it.
    private final class Open {
        var count = 0
    }

    init?(of node: UiNode, _ name: String) {
        let parts = (node.attribute(name) ?? "").split(separator: " ").map(String.init)
        guard parts.count >= 3 else {
            return nil
        }
        self.node = node
        self.name = name
        control = node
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

    // Gives it to what scrolls: a List or ScrollView, or the page or tab around a control that is in neither. For a control in a horizontal
    // ScrollView also to what is around that.
    func addToContainers() {
        let scrollsItself = name == "ScrollTo" && node.type != "Virtualize"
        var request = self
        var around = scrollsItself ? node : node.parent
        while let container = around {
            if Self.containers.contains(container.type) {
                container.scrollRequests.append(request)
                open.count += 1
                if scrollsItself || container.type != "HorizontalScrollView" {
                    return
                }
                request.control = container
                request.position = "MakeVisible"
                request.part = nil
            }
            around = container.parent
        }
    }

    // True for the last one of its containers.
    func isDoneByAll() -> Bool {
        open.count -= 1
        return open.count == 0
    }
}
