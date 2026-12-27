import XCTest

@MainActor
final class ProbeTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.kebechet.watchious.counter.watchkitapp")
    private var name_ = ""
    private var read = 0

    override func setUp() async throws { continueAfterFailure = true }

    private var log: String { app.descendants(matching: .any)["log"].firstMatch.value as? String ?? "?" }

    // What was added since the last note.
    private func note(_ what: String, picture: Bool = false) {
        let all = log
        print("ZZ \(name_) | \(what): \(all.count >= read ? String(all.dropFirst(read)) : all)")
        read = all.count
        if picture {
            let picture = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
            picture.name = "\(name_) \(what)"
            picture.lifetime = .keepAlways
            add(picture)
        }
    }

    private func pause(_ seconds: Double) { Thread.sleep(forTimeInterval: seconds) }

    private func open(_ arguments: String...) {
        name_ = arguments.joined(separator: " ")
        read = 0
        app.launchArguments = arguments.map { "--" + $0 }
        app.launch()
        _ = app.descendants(matching: .any)["log"].firstMatch.waitForExistence(timeout: 30)
        if arguments.contains("push=link") {
            app.buttons["Open"].firstMatch.tap()
        }
        pause(2.5)
        note("opened", picture: true)
    }

    private func turn(_ delta: Double, _ what: String) {
        XCUIDevice.shared.rotateDigitalCrown(delta: delta)
        pause(1.2)
        note("turned \(delta) \(what)")
    }

    private func tap(_ label: String) {
        let element = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", label)).firstMatch
        if element.exists && element.isHittable {
            element.tap()
            pause(1)
            note("tapped \(label)")
        } else {
            note("NOT THERE \(label)")
        }
    }

    private func toTop() {
        app.swipeDown(velocity: .fast)
        app.swipeDown(velocity: .fast)
        pause(1)
        note("back at the top", picture: true)
    }

    private func walk(_ arguments: String...) {
        name_ = arguments.joined(separator: " ")
        read = 0
        app.launchArguments = arguments.map { "--" + $0 }
        app.launch()
        _ = app.descendants(matching: .any)["log"].firstMatch.waitForExistence(timeout: 30)
        if arguments.contains("push=link") {
            app.buttons["Open"].firstMatch.tap()
        }
        pause(2.5)
        note("opened", picture: true)
        turn(0.2, "after opening")
        toTop()
        if !arguments.contains("single=true") {
            tap("M ")
            turn(0.2, "with M")
        }
        tap("First")
        turn(0.2, "after the text")
        toTop()
        tap("H ")
        turn(0.2, "with H")
        tap("Off")
        turn(0.2, "after Off")
        toTop()
        tap("On")
        turn(0.2, "after On")
        toTop()
        tap("Go")
        turn(0.2, "on the next page")
        let back = app.buttons["BackButton"].firstMatch
        if back.exists { back.tap() }
        pause(1.5)
        note("back", picture: true)
        turn(0.2, "after back")
    }

    private func natives(_ arguments: String...) {
        name_ = arguments.joined(separator: " ")
        read = 0
        app.launchArguments = (arguments + ["design=overlay", "native=true", "push=link"]).map { "--" + $0 }
        app.launch()
        _ = app.descendants(matching: .any)["log"].firstMatch.waitForExistence(timeout: 30)
        app.buttons["Open"].firstMatch.tap()
        pause(2.5)
        note("opened", picture: true)
        turn(0.2, "after opening")
        slider()
        turn(0.2, "with the slider")
        tap("H ")
        turn(0.2, "with H")
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.8)).tap()
        pause(1)
        note("tapped the wheel", picture: true)
        turn(0.2, "with the wheel")
        tap("H ")
        turn(0.2, "with H again")
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.82)).press(
            forDuration: 0.05, thenDragTo: app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.74)), withVelocity: .slow, thenHoldForDuration: 0.1)
        pause(1.5)
        note("dragged the wheel", picture: true)
        turn(0.2, "after the drag")
        slider()
        turn(0.2, "with the slider again")
        toTop()
        turn(0.2, "after scrolling")
    }

    private func slider() {
        let slider = app.sliders.firstMatch
        if slider.exists {
            slider.coordinate(withNormalizedOffset: CGVector(dx: 0.85, dy: 0.5)).tap()
            pause(1)
        }
        note("tapped the slider \(slider.exists)", picture: true)
    }

    func test01() { natives("nf=off", "first=H") }
    func test02() { natives("nf=off", "first=S") }
    func test03() { natives("nf=off", "first=W") }
    func test04() { natives("nf=off", "first=nil") }
    func test05() { natives("nf=turn", "first=H") }
    func test06() { natives("nf=turn", "first=S") }
    func test07() { natives("nf=turn", "first=W") }
    func test08() { natives("nf=turn", "first=nil") }
    func test09() { natives("nf=watch", "first=nil") }
    func test10() { natives("nf=watch", "first=W") }

    func test21() {
        for design in ["overlay", "rows"] {
            open("design=\(design)", "mode=delay7", "single=true", "wrap=true", "sens=medium")
            tap("H ")
            for _ in 0..<5 { turn(0.25, "") }
            for _ in 0..<5 { turn(-0.25, "") }
        }
    }
}
