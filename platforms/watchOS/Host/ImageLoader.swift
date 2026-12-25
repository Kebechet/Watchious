import ImageIO
import SwiftUI

// The images that pages show from the web or bring along as bytes (Image.cs). URLSession keeps the ones from the web on the watch as long
// as the server says.
@MainActor
final class ImageLoader {
    static let shared = ImageLoader()

    // Decoded, by address and size, for a row that is scrolled back onto the screen.
    private let pictures = NSCache<NSString, UIImage>()
    private var running: [URL: Task<Data?, Never>] = [:]
    private let session: URLSession

    private init() {
        pictures.totalCostLimit = 8 * 1024 * 1024
        let configuration = URLSessionConfiguration.default
        // Its own, so that the app's requests don't push the images out. URLSession keeps nothing in it that is larger than a twentieth.
        let folder = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first?.appending(path: "watchious-images")
        configuration.urlCache = URLCache(memoryCapacity: 1024 * 1024, diskCapacity: 64 * 1024 * 1024, directory: folder)
        configuration.httpMaximumConnectionsPerHost = 4
        configuration.timeoutIntervalForRequest = 30
        session = URLSession(configuration: configuration)
    }

    func loadedPicture(_ source: PictureSource) -> UIImage? {
        pictures.object(forKey: source.key)
    }

    // The bytes that an address starting with data: brings along.
    func decodedPicture(_ source: PictureSource) -> UIImage? {
        if let picture = loadedPicture(source) {
            return picture
        }
        guard let comma = source.address.firstIndex(of: ","), let data = Data(base64Encoded: String(source.address[source.address.index(after: comma)...])) else {
            return nil
        }
        return keep(source.decode(data), for: source)
    }

    // Nil when it can't be loaded, which is in the log.
    func load(_ source: PictureSource) async -> UIImage? {
        guard let url = URL(string: source.address) else {
            hostLog.warning("Not an address of an image: \(source.address, privacy: .public)")
            return nil
        }
        // Several views that wait for the same image download it once, also when one of them goes away.
        let task = running[url] ?? Task { await self.download(url) }
        running[url] = task
        let data = await task.value
        running[url] = nil
        guard let data else {
            return nil
        }
        let picture = await Task.detached { source.decode(data) }.value
        if picture == nil {
            hostLog.warning("Not a picture: \(source.address, privacy: .public)")
        }
        return keep(picture, for: source)
    }

    private func download(_ url: URL) async -> Data? {
        do {
            let (data, response) = try await session.data(from: url)
            let status = (response as? HTTPURLResponse)?.statusCode ?? 200
            if status == 200 {
                return data
            }
            hostLog.warning("The image \(url, privacy: .public) couldn't be loaded: the server answered with \(status)")
            if status == 404 || status == 410 {
                return nil
            }
        } catch {
            hostLog.warning("The image \(url, privacy: .public) couldn't be loaded: \(error, privacy: .public)")
        }
        // Without a connection, an old one is better than none.
        return session.configuration.urlCache?.cachedResponse(for: URLRequest(url: url))?.data
    }

    private func keep(_ picture: UIImage?, for source: PictureSource) -> UIImage? {
        if let picture {
            let pixels = Int(picture.size.width * picture.scale * picture.size.height * picture.scale)
            pictures.setObject(picture, forKey: source.key, cost: pixels * 4)
        }
        return picture
    }
}

// An address, and how large its picture is shown. Only as many of its pixels are decoded.
struct PictureSource: Hashable, Sendable {
    let address: String
    let width: CGFloat?
    let height: CGFloat?
    let aspect: String?
    let screen: CGSize
    let displayScale: CGFloat

    // watchOS itself refuses http, unless the app allows it.
    static func isAddress(_ source: String) -> Bool {
        source.hasPrefix("https://") || source.hasPrefix("http://") || source.hasPrefix("data:")
    }

    var isInPage: Bool {
        address.hasPrefix("data:")
    }

    var key: NSString {
        "\(width ?? 0) \(height ?? 0) \(aspect ?? "") \(address)" as NSString
    }

    func decode(_ data: Data) -> UIImage? {
        guard let source = CGImageSourceCreateWithData(data as CFData, [kCGImageSourceShouldCache: false] as CFDictionary),
              let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any],
              let pixelWidth = properties[kCGImagePropertyPixelWidth] as? CGFloat, let pixelHeight = properties[kCGImagePropertyPixelHeight] as? CGFloat,
              pixelWidth > 0, pixelHeight > 0
        else {
            return nil
        }
        // A photo that was taken with the phone on its side.
        let isTurned = (properties[kCGImagePropertyOrientation] as? Int ?? 1) >= 5
        let size = isTurned ? CGSize(width: pixelHeight, height: pixelWidth) : CGSize(width: pixelWidth, height: pixelHeight)
        let longestSide = max(size.width, size.height)
        let options = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceShouldCacheImmediately: true,
            kCGImageSourceThumbnailMaxPixelSize: max(1, (longestSide * scale(of: size)).rounded(.up)),
        ] as [CFString: Any]
        guard let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary) else {
            return nil
        }
        // In the size of all of its pixels, one point for each, as an app's own image without a BaseSize.
        return UIImage(cgImage: image, scale: CGFloat(max(image.width, image.height)) / longestSide, orientation: .up)
    }

    // How many of its pixels are needed, up to 1.
    private func scale(of picture: CGSize) -> CGFloat {
        let largest = 1024 / max(picture.width, picture.height)
        if aspect == "Center" {
            return min(1, largest)
        }
        let across = (width.map { min($0, screen.width) } ?? screen.width) / picture.width
        let down = (height.map { min($0, screen.height) } ?? screen.height) / picture.height
        let shown: CGFloat
        switch (width, height) {
        case (nil, nil):
            shown = min(1, across, down)
        case (_, nil):
            shown = across
        case (nil, _):
            shown = down
        default:
            shown = aspect == "AspectFill" || aspect == "Fill" ? max(across, down) : min(across, down)
        }
        return min(1, largest, shown * displayScale)
    }
}
