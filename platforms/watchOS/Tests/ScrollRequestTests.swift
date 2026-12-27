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

        try #require(ScrollRequest(of: label, "ScrollIntoView")).addToContainers()

        let request = try #require(page.scrollRequests.first)
        #expect(request.isAnimated)
        #expect(request.isDoneByAll())
    }

    @Test
    func controlInAHorizontalScrollView_IsAlsoBroughtOntoTheScreen() throws {
        let page = UiNode(id: 1, type: "Page")
        let row = UiNode(id: 2, type: "HorizontalScrollView")
        let label = UiNode(id: 3, type: "Label")
        row.parent = page
        label.parent = row
        label.attributes["ScrollIntoView"] = "4 true Center"

        try #require(ScrollRequest(of: label, "ScrollIntoView")).addToContainers()

        let inRow = try #require(row.scrollRequests.first)
        #expect(inRow.control === label)
        #expect(inRow.position == "Center")
        let inPage = try #require(page.scrollRequests.first)
        #expect(inPage.control === row)
        #expect(inPage.position == "MakeVisible")
        #expect(!inRow.isDoneByAll())
        #expect(inPage.isDoneByAll())
    }

    @Test
    func horizontalScrollView_ScrollsAlone() throws {
        let page = UiNode(id: 1, type: "Page")
        let row = UiNode(id: 2, type: "HorizontalScrollView")
        row.parent = page
        row.attributes["ScrollTo"] = "4 true End"

        try #require(ScrollRequest(of: row, "ScrollTo")).addToContainers()

        #expect(row.scrollRequests.count == 1)
        #expect(page.scrollRequests.isEmpty)
    }
}
