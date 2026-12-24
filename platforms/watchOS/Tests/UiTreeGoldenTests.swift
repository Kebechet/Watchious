import Foundation
import Testing
@testable import WatchiousHostTree

@MainActor
struct UiTreeGoldenTests {
    private nonisolated static let files = try! GoldenFile.all(in: URL(filePath: #filePath).appending(path: "../../../../tests/golden").standardized)

    @Test
    func goldenFilesAreFound() {
        #expect(!Self.files.isEmpty)
    }

    @Test(arguments: files.map(\.name))
    func treeBecomesTheRecordedOne(name: String) throws {
        let file = try #require(Self.files.first { $0.name == name })
        let tree = UiTree()
        for (index, batch) in file.batches.enumerated() {
            if batch.isRefused {
                #expect(throws: PatchError.self, "batch \(index + 1)") {
                    try tree.apply(batch.patches)
                }
            } else {
                try tree.apply(batch.patches)
                #expect(tree.root.describe() == batch.tree, "batch \(index + 1)")
            }
        }
    }
}
