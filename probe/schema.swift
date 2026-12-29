import Foundation
import FoundationModels
typealias D = DynamicGenerationSchema
func show(_ title: String, _ root: D, _ types: [D] = []) {
    do {
        let e = JSONEncoder(); e.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
        print("== \(title)\n   " + String(decoding: try e.encode(try GenerationSchema(root: root, dependencies: types)), as: UTF8.self))
    } catch { print("== \(title) ERROR \(error)") }
}
let unit = D(name: "unit", description: "TYPE choices", anyOf: ["C", "F"])
let one = D(name: "one", description: "TYPE one choice", anyOf: ["dog"])
let place = D(name: "place", description: "TYPE object", properties: [.init(name: "x", schema: D(type: String.self))])
let union = D(name: "union", description: "TYPE union", anyOf: [D(type: String.self), D(type: Int.self)])
let refs = D(name: "refs", description: "TYPE union of references", anyOf: [D(referenceTo: "place"), D(referenceTo: "unit")])
let all = [unit, one, place, union, refs]
func root(_ described: Bool) -> D {
    D(name: "root", description: "TYPE root", properties: ["unit", "one", "place", "union", "refs"].map {
        .init(name: "p_" + $0, description: described ? "PROPERTY \($0)" : nil, schema: D(referenceTo: $0)) })
}
show("types only", root(false), all)
show("types and properties", root(true), all)
show("list", D(name: "root", properties: [.init(name: "l", description: "PROPERTY list", schema: D(arrayOf: D(referenceTo: "unit")))]), [unit])
show("root choices", unit)
let cloud = PrivateCloudComputeLanguageModel()
for (name, capability) in [("vision", LanguageModelCapabilities.Capability.vision), ("guided", .guidedGeneration), ("reasoning", .reasoning), ("tools", .toolCalling)] {
    print("== cloud \(name) \(cloud.capabilities.contains(capability))")
}
