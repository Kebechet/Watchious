import XCTest
@testable import WatchiousHostTree

final class ItemIdsTests: XCTestCase {
    func testRangesHaveAllOfTheirIds() {
        XCTAssertEqual(ItemIds.parse("8-10,1-2,5"), [8, 9, 10, 1, 2, 5])
        XCTAssertEqual(ItemIds.parse("7"), [7])
        XCTAssertEqual(ItemIds.parse("1-1000").count, 1000)
    }

    func testNoItemsHaveNone() {
        XCTAssertEqual(ItemIds.parse(nil), [])
        XCTAssertEqual(ItemIds.parse(""), [])
    }
}
