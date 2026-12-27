import Foundation
import Testing
@testable import WatchiousHostTree

@MainActor
struct ScrollRequestTests {
    @Test
    func requestsGoToWhatScrolls() throws {
        let folder = URL(filePath: #filePath).appending(path: "../../../../tests/golden").standardized
        let file = try #require(GoldenFile.all(in: folder).first { $0.name == "scroll" })
        let tree = UiTree()
        for batch in file.batches.prefix(4) {
            try tree.apply(batch.patches)
        }

        let requests = try #require(tree.root.first(ofType: "List")).scrollRequests

        #expect(requests.map(\.node.type) == ["List", "Label"])
        #expect(requests.map(\.part) == ["Row", nil])
        #expect(requests.map(\.index) == [2, nil])
        #expect(requests.map(\.position) == ["Start", "Center"])
        #expect(requests.map(\.isAnimated) == [false, false])
        #expect(requests.map(\.answerName) == ["scrolledto", "scrolledintoview"])
    }

    @Test
    func controlOutsideAList_IsScrolledToByItsPage() throws {
        let page = UiNode(id: 1, type: "Page")
        let stack = UiNode(id: 2, type: "VStack")
        let label = UiNode(id: 3, type: "Label")
        stack.parent = page
        label.parent = stack
        label.attributes["ScrollIntoView"] = "4 true MakeVisible"

        let request = try #require(ScrollRequest(of: label, "ScrollIntoView"))

        #expect(request.container === page)
        #expect(request.isAnimated)
    }
}
