import Foundation
import WatchKit

// Compares what the host draws for a golden file with the picture in tests/screenshots/watchos/<watch>, which has a column for
// each batch. A picture that doesn't match is written to the results folder, with another one that shows where in red.
struct Screenshots {
    let references: URL
    let results: URL
    let isUpdate: Bool

    // The same text has slightly other edges on another Mac's GPU.
    private static let colorTolerance = 48
    private static let differentPixelsAllowed = 20

    private static let gap = 8

    // The app's window, without the time, which the system draws on top of it. watchOS has no public API for it; this app is
    // never published.
    @MainActor
    static func drawWindow() -> UIImage? {
        guard let applicationType = NSClassFromString("UIApplication") as? NSObject.Type,
              let application = applicationType.value(forKey: "sharedApplication") as? NSObject,
              let window = (application.value(forKey: "windows") as? [NSObject])?.first else {
            return nil
        }
        let device = WKInterfaceDevice.current()
        let selector = NSSelectorFromString("drawViewHierarchyInRect:afterScreenUpdates:")
        typealias Draw = @convention(c) (NSObject, Selector, CGRect, Bool) -> Bool
        let draw = unsafeBitCast(window.method(for: selector), to: Draw.self)
        UIGraphicsBeginImageContextWithOptions(device.screenBounds.size, true, device.screenScale)
        defer { UIGraphicsEndImageContext() }
        guard draw(window, selector, device.screenBounds, true) else {
            return nil
        }
        return UIGraphicsGetImageFromCurrentImageContext()
    }

    // Each view of the window with its place and its safe area.
    static func describeWindow() -> String {
        guard let applicationType = NSClassFromString("UIApplication") as? NSObject.Type,
              let application = applicationType.value(forKey: "sharedApplication") as? NSObject,
              let window = (application.value(forKey: "windows") as? [NSObject])?.first else {
            return ""
        }
        func describe(_ view: NSObject, _ indent: String) -> String {
            let place = ["frame", "safeAreaInsets"].map { "\($0) \(view.value(forKey: $0) ?? "")" }.joined(separator: ", ")
            let subviews = view.value(forKey: "subviews") as? [NSObject] ?? []
            return "\(indent)\(type(of: view)): \(place)\n" + subviews.map { describe($0, indent + "  ") }.joined()
        }
        return describe(window, "")
    }

    // Nil when there is none yet.
    func recorded(_ name: String) -> Pixels? {
        UIImage(contentsOfFile: references.appending(path: "\(name).png").path).flatMap { Pixels($0) }
    }

    // Whether the picture has this screen as its column with this number.
    static func has(_ picture: Pixels, _ screen: UIImage, asColumn index: Int) -> Bool {
        guard let screen = Pixels(screen), let column = picture.column(index, width: screen.width, gap: gap),
              column.height == screen.height else {
            return false
        }
        return screen.differences(from: column, tolerance: colorTolerance).count <= differentPixelsAllowed
    }

    func removeResults(of name: String) {
        for isSecondTry in [false, true] {
            let files = resultFiles(name, isSecondTry: isSecondTry)
            for file in [files.picture, files.difference, files.layouts] {
                try? FileManager.default.removeItem(at: file)
            }
        }
    }

    private func resultFiles(_ name: String, isSecondTry: Bool) -> (picture: URL, difference: URL, layouts: URL) {
        let base = isSecondTry ? "\(name)-again" : name
        return (
            results.appending(path: "\(base).png"), results.appending(path: "\(base)-difference.png"), results.appending(path: "\(base)-layout.txt")
        )
    }

    // Returns what is wrong, or nil.
    @MainActor
    func compare(_ name: String, _ screens: [UIImage], layouts: String, isSecondTry: Bool) -> String? {
        let actual = Pixels.joined(screens, gap: Self.gap)
        let reference = references.appending(path: "\(name).png")
        let (result, resultDifference, resultLayouts) = resultFiles(name, isSecondTry: isSecondTry)
        if isUpdate {
            return actual.write(to: reference) ? nil : "\(reference.path) couldn't be written"
        }

        if !layouts.isEmpty {
            try? layouts.write(to: resultLayouts, atomically: true, encoding: .utf8)
        }
        guard let expected = recorded(name) else {
            _ = actual.write(to: result)
            return "\(reference.path) doesn't exist"
        }
        guard expected.width == actual.width, expected.height == actual.height else {
            _ = actual.write(to: result)
            return "\(name): the picture is \(actual.width) x \(actual.height), \(reference.path) is \(expected.width) x \(expected.height)"
        }

        let (difference, count) = actual.differences(from: expected, tolerance: Self.colorTolerance)
        if count <= Self.differentPixelsAllowed {
            return nil
        }
        _ = actual.write(to: result)
        _ = difference.write(to: resultDifference)
        return "\(name): \(count) pixels differ from \(reference.path), see \(results.path)"
    }
}

struct Pixels {
    private(set) var width: Int
    let height: Int
    private(set) var bytes: [UInt8]

    private init(width: Int, height: Int, draw: (CGContext) -> Void) {
        self.width = width
        self.height = height
        bytes = [UInt8](repeating: 0, count: width * height * 4)
        bytes.withUnsafeMutableBytes { buffer in
            draw(Self.context(buffer.baseAddress, width, height))
        }
    }

    init?(_ image: UIImage) {
        guard let image = image.cgImage else {
            return nil
        }
        self.init(width: image.width, height: image.height) { context in
            context.draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
        }
    }

    static func joined(_ screens: [UIImage], gap: Int) -> Pixels {
        let images = screens.compactMap(\.cgImage)
        let width = images.map(\.width).reduce(0, +) + gap * max(images.count - 1, 0)
        return Pixels(width: width, height: images.map(\.height).max() ?? 0) { context in
            context.setFillColor(gray: 0.5, alpha: 1)
            context.fill(CGRect(x: 0, y: 0, width: context.width, height: context.height))
            var left = 0
            for image in images {
                context.draw(image, in: CGRect(x: left, y: 0, width: image.width, height: image.height))
                left += image.width + gap
            }
        }
    }

    func column(_ index: Int, width columnWidth: Int, gap: Int) -> Pixels? {
        let left = index * (columnWidth + gap)
        guard left + columnWidth <= width else {
            return nil
        }
        var column = self
        column.width = columnWidth
        column.bytes = (0..<height).flatMap { y in bytes[(y * width + left) * 4..<(y * width + left + columnWidth) * 4] }
        return column
    }

    func differences(from expected: Pixels, tolerance: Int) -> (picture: Pixels, count: Int) {
        var picture = self
        var count = 0
        for start in stride(from: 0, to: bytes.count, by: 4)
        where (start..<start + 3).contains(where: { abs(Int(bytes[$0]) - Int(expected.bytes[$0])) > tolerance }) {
            picture.bytes.replaceSubrange(start..<start + 4, with: [255, 0, 0, 255])
            count += 1
        }
        return (picture, count)
    }

    func write(to file: URL) -> Bool {
        var bytes = bytes
        let image = bytes.withUnsafeMutableBytes { Self.context($0.baseAddress, width, height).makeImage() }
        guard let image, let png = UIImage(cgImage: image).pngData() else {
            return false
        }
        do {
            try FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
            try png.write(to: file)
            return true
        } catch {
            return false
        }
    }

    private static func context(_ data: UnsafeMutableRawPointer?, _ width: Int, _ height: Int) -> CGContext {
        CGContext(
            data: data, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4,
            space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    }
}
