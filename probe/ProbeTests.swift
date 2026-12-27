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

    func test01() { walk("mode=task") }
    func test02() { walk("mode=appear") }
    func test03() { walk("mode=default") }
    func test04() { walk("mode=prefers") }
    func test05() { walk("mode=pageDefault") }
    func test06() { walk("mode=pageDefaultUser") }
    func test07() { walk("mode=pageAppear") }
    func test08() { walk("mode=pageTask") }
    func test09() { walk("mode=pageDelay") }
    func test10() { walk("mode=delay7") }
    func test11() { walk("mode=again") }
    func test12() { walk("mode=delay7", "single=true") }
    func test13() { walk("mode=pageDelay", "single=true") }
    func test14() { walk("mode=pageDefault", "single=true") }
    func test15() { walk("mode=delay7", "container=scroll") }
    func test16() { walk("mode=pageDefault", "container=scroll") }

    // Only how the page opens.
    func test20() {
        for mode in ["delay1", "delay4", "delay12"] {
            open("mode=\(mode)")
            turn(0.2, "after opening")
        }
        for mode in ["task", "default", "pageDefault", "pageTask", "delay7"] {
            open("mode=\(mode)", "pushed=false")
            turn(0.2, "after opening")
        }
        for mode in ["task", "default", "pageDefault"] {
            open("mode=\(mode)", "container=scroll", "pushed=false")
            turn(0.2, "after opening")
        }
    }

    func test21() {
        for control in ["wheel", "slider", "stepper"] {
            for mode in ["default", "pageDefault", "pageDelay", "delay7"] {
                open("mode=\(mode)", "control=\(control)")
                turn(0.2, "after opening")
            }
        }
    }

    func test22() {
        open("mode=pageDelay")
        for control in ["H ", "M ", "L "] {
            tap(control)
            turn(0.5, "")
            turn(0.5, "")
            turn(-1, "")
        }
    }

    func test23() {
        open("mode=pageDelay", "wrap=true")
        tap("H ")
        turn(0.1, "")
        turn(0.1, "")
        turn(0.5, "")
        turn(-0.5, "")
        turn(1, "")
    }

    // Does a row that grows while the focus moves make it jump?
    func test24() {
        for mode in ["task", "delay7", "pageDelay"] {
            open("mode=\(mode)", "growing=true")
            tap("M ")
            turn(0.1, "with M")
            pause(1)
            note("later")
        }
    }

    func test25() {
        open("page=pickers")
        for name in ["AA", "BB", "DD"] {
            tap(name)
            pause(1)
            note(name + " options", picture: true)
            let feet = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH 'Feet'")).firstMatch
            if feet.exists { feet.tap() }
            pause(1.5)
            note(name + " chosen", picture: true)
            tap(name)
            pause(1)
            note(name + " options again", picture: true)
            let miles = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH 'Miles'")).firstMatch
            if miles.exists { miles.tap() }
            pause(1.5)
        }
        note("end", picture: true)
    }
}
