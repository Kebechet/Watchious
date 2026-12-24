import Foundation
#if canImport(WatchiousHostTree)
@testable import WatchiousHostTree
#endif

// The files in tests/golden: batches of patches from the C# renderer, and the tree a host must have after each. Their format is
// described in Watchious.Core.Tests' GoldenFile.cs, which writes them.
struct GoldenFile {
    let name: String
    let batches: [GoldenBatch]

    static func all(in folder: URL) throws -> [GoldenFile] {
        try FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)
            .filter { $0.pathExtension == "golden" }
            .sorted { $0.lastPathComponent < $1.lastPathComponent }
            .map(GoldenFile.init)
    }

    private init(_ file: URL) throws {
        name = file.deletingPathExtension().lastPathComponent
        var batches: [GoldenBatch] = []
        for line in try String(contentsOf: file, encoding: .utf8).components(separatedBy: "\n") {
            if line.hasPrefix("> "), let patches = Data(base64Encoded: String(line.dropFirst(2))) {
                batches.append(GoldenBatch(patches: patches, tree: []))
            } else if line.hasPrefix("| ") {
                batches[batches.count - 1].tree.append(String(line.dropFirst(2)))
            }
        }
        self.batches = batches
    }
}

// Without a tree when a host must refuse it.
struct GoldenBatch {
    let patches: Data
    var tree: [String]

    var isRefused: Bool {
        tree.isEmpty
    }
}

extension UiNode {
    func describe(indent: String = "") -> [String] {
        var line = "\(indent)\(id) \(type)"
        if let text {
            line += " \(quoted(text))"
        }
        for (name, value) in attributes.sorted(by: { $0.key < $1.key }) {
            line += " \(name)=\(quoted(value))"
        }
        for (name, handler) in events.sorted(by: { $0.key < $1.key }) {
            line += " @\(name)=\(handler)"
        }
        return [line] + children.flatMap { $0.describe(indent: indent + "  ") }
    }
}

private func quoted(_ text: String) -> String {
    // Scalar by scalar, as Swift takes "\r\n" for one character.
    var result = ""
    for scalar in text.unicodeScalars {
        switch scalar {
        case "\\":
            result += "\\\\"
        case "\n":
            result += "\\n"
        case "\r":
            result += "\\r"
        case "\t":
            result += "\\t"
        case "\"":
            result += "\\\""
        default:
            result.unicodeScalars.append(scalar)
        }
    }
    return "\"\(result)\""
}
