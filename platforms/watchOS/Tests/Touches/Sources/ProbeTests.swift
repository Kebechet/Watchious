import XCTest

@MainActor
final class ProbeTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")

    func testAll1() { probe("all", 1) }
    func testAll6() { probe("all", 6) }
    func testOld1() { probe("old", 1) }
    func testOld6() { probe("old", 6) }
    func testNone1() { probe("none", 1) }
    func testNone6() { probe("none", 6) }

    private func probe(_ variant: String, _ seconds: Int) {
        continueAfterFailure = true
        app.launchArguments = ["--watchious-route=/growing/\(seconds)"]
        app.launchEnvironment = ["CROWN_VARIANT": variant]
        app.launch()
        let value = app.staticTexts["Probe"].firstMatch
        XCTAssertTrue(value.waitForExistence(timeout: 30))
        picture("opened")
        XCTAssertTrue(app.staticTexts["Line 1"].waitForExistence(timeout: 20))
        for turn in 1...3 {
            Thread.sleep(forTimeInterval: 2.5)
            let before = value.exists ? value.value as? String : nil
            XCUIDevice.shared.rotateDigitalCrown(delta: 0.3)
            Thread.sleep(forTimeInterval: 1)
            let after = value.exists ? value.value as? String : nil
            picture("turn \(turn)")
            print("ZZ \(variant) \(seconds) turn \(turn): \(before ?? "gone") -> \(after ?? "gone")")
        }
        let tree = XCTAttachment(string: app.debugDescription)
        tree.name = "tree"
        tree.lifetime = .keepAlways
        add(tree)
    }

    private func picture(_ name: String) {
        let attachment = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
