// swift-tools-version: 6.2
import Foundation
import PackageDescription

// Only for the tests of the host's tree and texts, which need no watch: `swift test` in this folder. The host itself is compiled by
// Kebechet.Watchious.Sdk's build scripts, from the sources in Host.
let tree = ["UiTree.swift", "UiNode.swift", "ScrollRequest.swift", "TypedText.swift", "ItemIds.swift"]
let rest = try FileManager.default.contentsOfDirectory(atPath: Context.packageDirectory + "/Host").filter { !tree.contains($0) }

let package = Package(
    name: "WatchiousHost",
    platforms: [.macOS(.v14)],
    targets: [
        .target(name: "WatchiousHostTree", path: "Host", exclude: rest, sources: tree),
        .testTarget(name: "WatchiousHostTreeTests", dependencies: ["WatchiousHostTree"], path: "Tests", exclude: ["Simulator", "Touches"]),
    ],
    swiftLanguageModes: [.v5]
)
