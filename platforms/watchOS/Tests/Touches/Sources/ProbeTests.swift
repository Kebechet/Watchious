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

    func test01() { for w in ["restLeaves", "restGone"] { walk("way=\(w)", "container=scroll") } }
    func test02() { for w in ["wheelId", "wheelIdLater"] { walk("way=\(w)", "container=scroll") } }
    func test03() { for p in [1, 50, 300] { walk("way=wheelGone", "container=scroll", "pause=\(p)") } }
    func test04() { walk("way=wheelGoneLater", "container=scroll", "pause=100") }
    func test05() { for w in ["scrollId", "scrollTo"] { walk("way=\(w)", "container=scroll") } }
    func test06() { walk("way=wheelGone", "container=plain", "pause=100") }
}
