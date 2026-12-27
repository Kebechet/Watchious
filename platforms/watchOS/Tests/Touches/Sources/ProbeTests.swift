import XCTest

@MainActor
final class ProbeTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")
    private var name_ = ""
    private var read = 0

    override func setUp() async throws { continueAfterFailure = true }

    private var log: String { app.descendants(matching: .any)["log"].firstMatch.value as? String ?? "?" }

    private func note(_ what: String) {
        let all = log
        print("ZZ \(name_) | \(what): \(all.count >= read ? String(all.dropFirst(read)) : all)")
        read = all.count
        let picture = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        picture.name = "\(name_) \(what)"
        picture.lifetime = .keepAlways
        add(picture)
    }

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    private func turn(_ what: String) {
        XCUIDevice.shared.rotateDigitalCrown(delta: 0.25)
        pause(1.5)
        note(what)
    }

    private func walk(_ arguments: String...) {
        name_ = arguments.joined(separator: " ")
        read = 0
        app.launchArguments = arguments.map { "--" + $0 }
        app.launch()
        _ = app.descendants(matching: .any)["log"].firstMatch.waitForExistence(timeout: 30)
        for _ in 0..<40 where !log.contains("[take]") && !arguments.contains("given=false") {
            pause(0.5)
        }
        pause(2)
        note("taken")
        turn("turned")
        turn("turned again")
    }

    func test01() { for c in ["scroll", "plain", "list"] { walk("way=reset", "container=\(c)") } }
    func test02() { for c in ["scroll", "plain", "list"] { walk("way=resetFirst", "container=\(c)") } }
    func test03() { for c in ["scroll", "list"] { walk("way=default", "container=\(c)") } }
    func test04() { for c in ["scroll", "list"] { walk("way=rest", "container=\(c)") } }
    func test05() { for c in ["scroll", "plain", "list"] { walk("way=blink", "container=\(c)") } }
    func test06() { walk("way=blinkLater", "container=scroll") }
    func test07() { for p in [1, 20, 500] { walk("way=blink", "container=scroll", "pause=\(p)") } }
}
