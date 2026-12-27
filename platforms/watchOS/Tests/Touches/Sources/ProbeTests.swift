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

    func test01() { walk("mode=retry") }
    func test02() { walk("mode=retry", "interactions=edit") }
    func test03() { walk("mode=retry", "interactions=edit", "push=link") }
    func test04() { walk("design=owner") }
    func test05() { walk("design=owner", "interactions=edit") }
    func test06() { walk("design=owner", "push=link") }
    func test07() { walk("design=overlay") }
    func test08() { walk("design=overlay", "push=link") }
    func test09() { walk("design=overlay", "pushed=false") }
    func test10() { walk("design=overlay", "container=scroll", "push=link") }
    func test11() { walk("design=background", "push=link") }
    func test12() { walk("design=overlay", "interactions=edit", "push=link") }
    func test13() { walk("mode=plain") }

    // How far a turn goes.
    func test20() {
        for sensitivity in ["high", "medium", "low"] {
            for design in ["overlay", "rows"] {
                open("design=\(design)", "mode=delay7", "single=true", "sens=\(sensitivity)")
                tap("H ")
                turn(0.5, "")
                turn(0.5, "")
                turn(-1, "")
            }
        }
    }

    func test21() {
        for design in ["overlay", "rows"] {
            open("design=\(design)", "mode=delay7", "single=true", "wrap=true")
            tap("H ")
            for _ in 0..<14 { turn(0.03, "") }
            for _ in 0..<14 { turn(-0.03, "") }
        }
    }

    // Do SwiftUI's own controls take the crown from the page's, and give it back?
    func test22() {
        for design in ["overlay", "owner"] {
            open("design=\(design)", "native=true", "push=link")
            turn(0.1, "after opening")
            let slider = app.sliders.firstMatch
            if slider.exists {
                slider.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5)).tap()
                pause(1)
            }
            note("tapped the slider \(slider.exists)", picture: true)
            turn(0.1, "with the slider")
            tap("H ")
            turn(0.1, "with H")
            app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.62)).tap()
            pause(1)
            note("tapped the wheel", picture: true)
            turn(0.1, "with the wheel")
            tap("H ")
            turn(0.1, "with H again")
        }
    }
}
