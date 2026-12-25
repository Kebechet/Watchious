import XCTest
@testable import WatchiousHostTree

final class TypedTextTests: XCTestCase {
    func testLineBreaksAroundAnEditStay() {
        let old = "Milk\nBread\nEggs"

        XCTAssertEqual("Milk Bread Eggs".withLineBreaks(of: old), old)
        XCTAssertEqual("Milk Bread Eggs, 12".withLineBreaks(of: old), "Milk\nBread\nEggs, 12")
        XCTAssertEqual("Milk White bread Eggs".withLineBreaks(of: old), "Milk\nWhite bread\nEggs")
        XCTAssertEqual("Oat milk Bread Eggs".withLineBreaks(of: old), "Oat milk\nBread\nEggs")
        XCTAssertEqual("MilkBread Eggs".withLineBreaks(of: old), "MilkBread\nEggs")
    }

    func testAnotherTextHasNoLineBreaksOfTheOldOne() {
        XCTAssertEqual("Call Ada".withLineBreaks(of: "Milk\nBread"), "Call Ada")
        XCTAssertEqual("".withLineBreaks(of: "Milk\nBread"), "")
        XCTAssertEqual("Milk and bread".withLineBreaks(of: "Milk bread"), "Milk and bread")
    }

    // An emoji is two of C#'s characters, a flag four.
    func testATooLongTextIsCutBetweenLetters() {
        XCTAssertEqual("Morning run".shortened(to: 7), "Morning")
        XCTAssertEqual("Run".shortened(to: 3), "Run")
        XCTAssertEqual("Run 🏃".shortened(to: 5), "Run ")
        XCTAssertEqual("Run 🏃".shortened(to: 6), "Run 🏃")
        XCTAssertEqual("🇸🇰🇨🇿".shortened(to: 7), "🇸🇰")
        XCTAssertEqual("Run".shortened(to: 0), "")
    }
}
