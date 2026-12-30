import Foundation
import SwiftUI

@MainActor let watchiousHostExtensions: [any WatchiousHostExtension] = []

@MainActor func registerWatchiousNativeViews() {
    WatchiousNativeViews.register("Meter") { Meter(view: $0) }
}

// The native view of the golden files (GoldenNativeView.cs).
private struct Meter: View {
    let view: WatchiousNativeView
    @Environment(\.isEnabled) private var isEnabled

    var body: some View {
        let level = view.attribute("Level").flatMap(Double.init) ?? 0
        if view.isFullScreen {
            ZStack {
                Color(white: 0.27)
                    .ignoresSafeArea()
                meter(level: level)
            }
        } else {
            meter(level: level)
        }
    }

    private func meter(level: Double) -> some View {
        VStack(spacing: 4) {
            if let text = view.attribute("Text") {
                Text(text)
                    .bold(view.attribute("IsBold") == "true")
            }
            GeometryReader { geometry in
                (view.color("BarColor") ?? .green)
                    .frame(width: geometry.size.width * level)
                ForEach(view.parts.filter { $0.name == "Mark" }) { mark in
                    (mark.color("MarkColor") ?? .white)
                        .frame(width: 6)
                        .offset(x: (geometry.size.width - 6) * (mark.attribute("Position").flatMap(Double.init) ?? 0))
                        .onTapGesture { mark.dispatch("chosen", value: "1") }
                }
            }
            .frame(height: view.isFullScreen ? 64 : 8)
            .background(.gray)
        }
        .opacity(isEnabled ? 1 : 0.4)
    }
}

// Draws the golden files (tests/golden) in the watchOS simulator, to see that each control reads what C# sends it: the files
// have every attribute of every control (HostCoverageTests in C# checks it). .github/scripts/watchos-golden.sh compiles the
// SwiftUI host with this file, which stands in for the functions .NET exports to the host (Watchious.h), and passes:
//
//   --watchious-golden=<folder>        the golden files, which an app in the simulator can read from the Mac
//   --watchious-result=<file>          gets a line for each problem, and "done" at the end. Until then its last line is what is drawn now.
//   --watchious-screenshots=<folder>   the pictures the files are compared with (Screenshots.swift), if they should be
//   --watchious-differences=<folder>   gets the pictures that don't match
//   --watchious-update-screenshots=1   writes the pictures instead
//
// or, for the pages that the C# tests record (RecordedPagesTests, ReferenceSiteTests), which PagesCheck.swift looks at:
//
//   --watchious-pages=<folder>         the recorded pages
//   --watchious-page-pictures=<folder> gets a picture of each
//   --watchious-screens=<number>       how many screens of a page the picture has at most
final class GoldenRuntime: @unchecked Sendable {
    static let shared = GoldenRuntime()

    // The C# side's own, and what only Wear OS has.
    private static let notForThisHost: Set<String> = [
        "Page.Route", "Image.MaterialIcon", "Button.MaterialIcon", "IconButton.MaterialIcon", "ToolbarItem.MaterialIcon", "Card.MaterialIcon", "SwipeItem.MaterialIcon",
        "NavigationStack.UseDynamicColor", "TextField.UseSystemInput",
        // Over the app once something fails (ErrorOverlay).
        "NavigationStack.ErrorText", "NavigationStack.DismissText",
        // On the screen that a tap on it opens (DatePickers.swift).
        "DatePicker.MinimumDate", "DatePicker.MaximumDate",
        // In a notification (NotificationViews.swift).
        "Notification.Id", "Notification.IsInteractive",
    ]

    // Not about what a control looks like here: they show what other files show too, only Wear OS draws them, or they show what the watch plays
    // or a notification.
    private static let withoutPicture: Set<String> = [
        "applenowplayingview", "every-view", "failed-batch", "navigation", "notification-view", "refused-batches", "timers", "watchious-texts", "wearcurvedtext", "weartimetext",
    ]

    private static let signInPage = "ASWebAuthenticationSession"

    // In seconds. A dialog waits until the one before it has left the screen.
    private static let animated: [String: TimeInterval] = ["back": 1, "navigation": 1, "modal": 2, "page-title": 1, "tabs": 1, "animations": 1, "dialog": 3, "confirmation": 1]

    // How many pictures may still get more time to become the recorded one, so that a change of the look doesn't take forever.
    private var latePictures = 10

    // How many files may be drawn once more, for the same reason.
    private var secondTries = 3

    private let answers = DispatchSemaphore(value: 0)
    private var isApplied = false
    private var problems: [String] = []
    // Only touched on the main thread.
    private var drawnFile = ""
    private var unexpectedEvents: [String] = []
    private var sent: Set<String> = []
    private var read: Set<String> = []
    private let closedConfirmations = DispatchSemaphore(value: 0)

    func start(_ applyPatches: @escaping watchious_patches_callback) {
        Thread.detachNewThread {
            do {
                if Self.argument("pages").isEmpty {
                    try self.drawAll(applyPatches)
                } else {
                    try self.checkPages(applyPatches)
                }
            } catch {
                self.problems.append("\(error)")
            }
            self.write("done")
        }
    }

    // As it goes on, for the case that the app never gets to its end.
    private func write(_ state: String) {
        let result = (problems + [state]).joined(separator: "\n") + "\n"
        try? result.write(toFile: Self.argument("result"), atomically: true, encoding: .utf8)
    }

    func answer(isApplied: Bool) {
        self.isApplied = isApplied
        answers.signal()
    }

    // The host's controls call it on the main thread. Nobody touches this watch, so only a confirmation has something to tell, that its
    // time is over, a Virtualize, which of its rows are on the screen, what the page has scrolled, that it is there, and the first
    // control that the crown turns, that it has the crown.
    func receive(_ eventName: String) {
        if drawnFile == "confirmation" {
            closedConfirmations.signal()
        } else if !["range", "scrolledto", "scrolledintoview", "focuschanged"].contains(eventName) {
            unexpectedEvents.append("\(drawnFile): \(eventName) without a touch")
        }
    }

    private func drawAll(_ applyPatches: watchious_patches_callback) throws {
        if NSClassFromString(Self.signInPage) != nil {
            problems.append("The library of the sign-in page is loaded at the start: https://github.com/Kebechet/Watchious/issues/496")
        }
        DispatchQueue.main.sync {
            UiNode.onAttributeRead = { type, name in self.read.insert("\(type).\(name)") }
        }
        let screenshots = Self.argument("screenshots")
        let pictures = screenshots.isEmpty ? nil : Screenshots(
            references: URL(filePath: screenshots), results: URL(filePath: Self.argument("differences")),
            isUpdate: Self.argument("update-screenshots") == "1"
        )
        let files = try GoldenFile.all(in: URL(filePath: Self.argument("golden")))
        if files.isEmpty {
            problems.append("There are no golden files in \(Self.argument("golden")).")
        }

        for file in files {
            pictures?.removeResults(of: file.name)
            guard let problem = draw(file, applyPatches, pictures) else {
                continue
            }
            // On a slow simulator SwiftUI seldom puts a page in the wrong place: https://github.com/Kebechet/Watchious/issues/300
            // A change of the look differs the second time too.
            if secondTries > 0 {
                secondTries -= 1
                if draw(file, applyPatches, pictures, isSecondTry: true) == nil {
                    problems.append("note: \(problem). It was as recorded the second time.")
                    continue
                }
            }
            problems.append(problem)
        }

        if let pictures {
            write("Drawing the complications and the cards")
            problems += DispatchQueue.main.sync {
                MainActor.assumeIsolated { GlancePictures.compare(with: pictures, from: URL(filePath: Self.argument("glance"))) }
            }
        }
        problems += DispatchQueue.main.sync { MainActor.assumeIsolated(Self.signInProblems) }
        problems += DispatchQueue.main.sync { unexpectedEvents }
        let unread = DispatchQueue.main.sync { sent.subtracting(read).subtracting(Self.notForThisHost) }
        for name in unread.sorted() where !name.hasPrefix("Wear.") {
            problems.append("\(name) is never read")
        }
    }

    // The compiler can't check the names that the host calls it by. The device tests open the page.
    @MainActor
    private static func signInProblems() -> [String] {
        var problems: [String] = []
        for (scheme, host, path) in [("com.example.app", "", ""), ("https", "example.com", "/signed-in")] {
            let session = WatchiousWebAuthentication.createSession(
                url: URL(string: "https://example.com/authorize")!, scheme: scheme, host: host, path: path, completionHandler: { _, _ in })
            guard let session, (session as AnyObject).isKind(of: NSClassFromString(signInPage)!) else {
                problems.append("There is no sign-in page for \(scheme).")
                continue
            }
            session.prefersEphemeralWebBrowserSession = true
            if !session.prefersEphemeralWebBrowserSession || !session.canStart {
                problems.append("The sign-in page for \(scheme) can't start.")
            }
        }
        let closed = NSError(domain: "com.apple.AuthenticationServices.WebAuthenticationSession", code: 1)
        if !WatchiousWebAuthentication.isClosedByUser(closed) || WatchiousWebAuthentication.isClosedByUser(CocoaError(.fileNoSuchFile)) {
            problems.append("The host doesn't know when the user closed the sign-in page.")
        }
        return problems
    }

    private func checkPages(_ applyPatches: watchious_patches_callback) throws {
        let files = try GoldenFile.all(in: URL(filePath: Self.argument("pages")))
        if files.isEmpty {
            problems.append("There are no recorded pages in \(Self.argument("pages")).")
        }
        DispatchQueue.main.sync {
            MainActor.assumeIsolated {
                TextLayoutReporter.onTextLayouts = { PagesCheck.shared.report($0, $1, $2) }
            }
        }
        for file in files {
            DispatchQueue.main.sync {
                MainActor.assumeIsolated {
                    WatchiousStore.shared.reset()
                    PagesCheck.shared.start()
                }
            }
            Thread.sleep(forTimeInterval: 0.2)
            for (index, batch) in file.batches.enumerated() {
                write("Drawing \(file.name), batch \(index + 1)")
                let bytes = [UInt8](batch.patches)
                applyPatches(bytes, Int32(bytes.count))
                answers.wait()
            }
            // The page moves in.
            Thread.sleep(forTimeInterval: 1)
            DispatchQueue.main.sync { MainActor.assumeIsolated { PagesCheck.shared.scrollToTop() } }
            Thread.sleep(forTimeInterval: 0.1)

            var screens: [UIImage] = []
            var hasMore = true
            while hasMore, screens.count < 100 {
                write("Drawing \(file.name), screen \(screens.count + 1)")
                // A page that never rests has a ProgressView without a value or a running timer.
                let settled = DispatchQueue.main.sync(execute: isSpinning) ? nil : drawSettledWindow { _ in true }
                // TextLayoutReporter tells the texts' places twice in this time.
                Thread.sleep(forTimeInterval: 0.1)
                hasMore = DispatchQueue.main.sync {
                    MainActor.assumeIsolated {
                        PagesCheck.shared.check()
                        if let screen = settled ?? Screenshots.drawWindow() {
                            screens.append(screen)
                        }
                        return PagesCheck.shared.scroll()
                    }
                }
                Thread.sleep(forTimeInterval: 0.1)
            }
            DispatchQueue.main.sync {
                MainActor.assumeIsolated {
                    problems += PagesCheck.shared.problems().map { "\(file.name): \($0)" }
                    let picture = URL(filePath: Self.argument("page-pictures")).appending(path: "\(file.name).png")
                    _ = Pixels.joined(Array(screens.prefix(Int(Self.argument("screens")) ?? 12)), gap: 8).write(to: picture)
                }
            }
        }
    }

    // Returns what is wrong with its pictures, or nil.
    private func draw(
        _ file: GoldenFile, _ applyPatches: watchious_patches_callback, _ pictures: Screenshots?, isSecondTry: Bool = false
    ) -> String? {
        DispatchQueue.main.sync {
            drawnFile = file.name
            MainActor.assumeIsolated {
                SimulatedAmbient.shared.isAmbient = file.name == "ambient"
                WatchiousStore.shared.reset()
            }
        }
        // Gone from the screen, as C# numbers the nodes of each file alike: SwiftUI would take the first page for that of the file before.
        Thread.sleep(forTimeInterval: 0.2)
        var screens: [UIImage] = []
        var layouts = ""
        let recorded = pictures?.isUpdate == false ? pictures?.recorded(file.name) : nil
        for (index, batch) in file.batches.enumerated() {
            write("Drawing \(file.name), batch \(index + 1)")
            let bytes = [UInt8](batch.patches)
            applyPatches(bytes, Int32(bytes.count))
            answers.wait()
            if isApplied == batch.isRefused {
                problems.append("\(file.name), batch \(index + 1): \(isApplied ? "applied, but it must be refused" : "refused")")
            }
            if file.name == "dialog" {
                // As on a busy watch, where SwiftUI tells that a dialog has left the screen only when the next one has long been there.
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.3) {
                    Thread.sleep(forTimeInterval: 1.5)
                }
            }
            // The host answers once it has the batch; SwiftUI draws it after that, a pushed page and a dialog with an animation.
            Thread.sleep(forTimeInterval: Self.animated[file.name] ?? 0.2)
            DispatchQueue.main.sync {
                MainActor.assumeIsolated {
                    Self.addAttributes(of: WatchiousStore.shared.tree.root, to: &sent)
                }
            }
            if pictures != nil, !Self.withoutPicture.contains(file.name), !DispatchQueue.main.sync(execute: isSpinning) {
                waitUntilScrolled()
                let looksRecorded = { screen in recorded.map { Screenshots.has($0, screen, asColumn: screens.count) } ?? true }
                // Nothing says how a new one should look in the end, so it has to stay the same for a second.
                if let screen = drawSettledWindow(rest: recorded == nil ? 10 : 1, looksRecorded: looksRecorded) {
                    // Of the second time all of them, to compare the wrong one with.
                    if isSecondTry || !looksRecorded(screen) {
                        layouts += "== screen \(screens.count + 1)\n" + DispatchQueue.main.sync { MainActor.assumeIsolated { Screenshots.describeWindow() } }
                    }
                    screens.append(screen)
                } else {
                    problems.append("\(file.name), batch \(index + 1): never looks the same twice")
                }
            }
            // The first dialog of the next file has the id of this one, which has its answer then.
            if file.name == "confirmation", index == 1, closedConfirmations.wait(timeout: .now() + 20) == .timedOut {
                problems.append("\(file.name): never closes by itself")
            }
        }
        guard let pictures, !screens.isEmpty else {
            return nil
        }
        return DispatchQueue.main.sync {
            MainActor.assumeIsolated { pictures.compare(file.name, screens, layouts: layouts, isSecondTry: isSecondTry) }
        }
    }

    // The host forgets a request once it is there.
    private func waitUntilScrolled() {
        func isScrolling(_ node: UiNode) -> Bool {
            !node.scrollRequests.isEmpty || node.children.contains(where: isScrolling)
        }
        for _ in 0..<50 {
            let isScrolling = DispatchQueue.main.sync { MainActor.assumeIsolated { isScrolling(WatchiousStore.shared.tree.root) } }
            if !isScrolling {
                return
            }
            Thread.sleep(forTimeInterval: 0.1)
        }
    }

    // Once it looks the same twice: a toggle, for example, moves its knob first. On a slow simulator it may do so before it is done,
    // as a control gets the crown a moment after its page is there, so one that isn't the recorded one gets the rest of the time to become it.
    private func drawSettledWindow(rest: Int = 1, looksRecorded: (UIImage) -> Bool) -> UIImage? {
        var last: Data?
        var settled: UIImage?
        var same = 0
        for _ in 0..<50 {
            let image = DispatchQueue.main.sync { MainActor.assumeIsolated { Screenshots.drawWindow() } }
            let png = image?.pngData()
            same = png == last ? same + 1 : 0
            if let image, same >= rest {
                if latePictures == 0 || looksRecorded(image) {
                    return image
                }
                settled = image
            }
            last = png
            Thread.sleep(forTimeInterval: 0.1)
        }
        if settled != nil {
            latePictures -= 1
        }
        return settled
    }

    // A ProgressView without a value or a timer turns forever, so there is no picture of it. Nor is there one of a control that repeats
    // something or is still on its way.
    private func isSpinning() -> Bool {
        func isSpinning(_ node: UiNode) -> Bool {
            node.type == "ProgressView" && node.attributes["Value"] == nil && node.attributes["TimerStart"] == nil
                || node.attributes["IsRefreshing"] != nil || node.attributes["RepeatingAnimation"] != nil || node.attributes["Motion"] != nil
                || node.children.contains(where: isSpinning)
        }
        return MainActor.assumeIsolated { isSpinning(WatchiousStore.shared.tree.root) }
    }

    private static func addAttributes(of node: UiNode, to names: inout Set<String>) {
        for name in node.attributes.keys {
            names.insert("\(node.type).\(name)")
        }
        for child in node.children {
            addAttributes(of: child, to: &names)
        }
    }

    private static func argument(_ name: String) -> String {
        let prefix = "--watchious-\(name)="
        return ProcessInfo.processInfo.arguments.first { $0.hasPrefix(prefix) }.map { String($0.dropFirst(prefix.count)) } ?? ""
    }
}

@_cdecl("watchious_start_runtime")
public func watchiousGoldenStartRuntime() {
}

@_cdecl("watchious_start")
public func watchiousGoldenStart(_ applyPatches: watchious_patches_callback?, _ reportError: watchious_text_callback?) -> Int32 {
    guard let applyPatches else {
        return 1
    }
    GoldenRuntime.shared.start(applyPatches)
    return 0
}

@_cdecl("watchious_dispatch")
public func watchiousGoldenDispatch(_ eventHandlerId: UInt64, _ eventName: UnsafePointer<CChar>?, _ value: UnsafePointer<CChar>?) -> Int32 {
    GoldenRuntime.shared.receive(eventName.map { String(cString: $0) } ?? "")
    return 0
}

@_cdecl("watchious_open_route")
public func watchiousGoldenOpenRoute(_ routeOrLink: UnsafePointer<CChar>?) {
}

@_cdecl("watchious_patches_applied")
public func watchiousGoldenPatchesApplied() {
    GoldenRuntime.shared.answer(isApplied: true)
}

@_cdecl("watchious_patches_failed")
public func watchiousGoldenPatchesFailed(_ error: UnsafePointer<CChar>?) {
    GoldenRuntime.shared.answer(isApplied: false)
}
