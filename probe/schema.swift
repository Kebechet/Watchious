import Foundation
import FoundationModels

let encoder = JSONEncoder()
encoder.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
func show(_ name: String, _ make: () throws -> GenerationSchema) {
    do {
        let schema = try make()
        print("== \(name)\n   \(String(decoding: try encoder.encode(schema), as: UTF8.self))")
    } catch { print("== \(name)\n   ERROR \(String(reflecting: error).prefix(400))") }
}
func decode(_ name: String, _ json: String) { show(name) { try JSONDecoder().decode(GenerationSchema.self, from: Data(json.utf8)) } }

show("apple's own") {
    let person = DynamicGenerationSchema(name: "Person", description: "Someone", properties: [
        .init(name: "name", description: "The name", schema: .init(type: String.self)),
        .init(name: "age", schema: .init(type: Int.self, guides: [.range(1...6)]), isOptional: true),
        .init(name: "color", schema: .init(name: "Color", anyOf: ["red", "blue"])),
        .init(name: "tags", schema: .init(arrayOf: .init(type: String.self), minimumElements: 1, maximumElements: 3)),
        .init(name: "size", schema: .init(type: Double.self)), .init(name: "ok", schema: .init(type: Bool.self)),
        .init(name: "either", schema: .init(name: "Either", anyOf: [.init(type: String.self), .init(type: Int.self)]))])
    return try GenerationSchema(root: person, dependencies: [])
}
show("apple's empty") { try GenerationSchema(root: .init(name: "Empty", properties: []), dependencies: []) }
show("apple's string") { try GenerationSchema(root: .init(type: String.self), dependencies: []) }
decode("net tool", ##"{"type":"object","properties":{"city":{"description":"The city","type":"string"},"days":{"type":"integer","default":3}},"required":["city"]}"##)
decode("net tool with title", ##"{"title":"getWeather","description":"d","type":"object","properties":{"city":{"description":"The city","type":"string"},"days":{"type":"integer"}},"required":["city"],"additionalProperties":false}"##)
decode("net tool with title and order", ##"{"title":"getWeather","type":"object","x-order":["city","days"],"properties":{"city":{"type":"string"},"days":{"type":"integer"}},"required":["city"],"additionalProperties":false}"##)
decode("no parameters", ##"{"type":"object","properties":{}}"##)
decode("no parameters with title", ##"{"title":"x","type":"object","x-order":[],"properties":{},"required":[],"additionalProperties":false}"##)
decode("nullable", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{"type":["string","null"]}},"required":["a"],"additionalProperties":false}"##)
decode("enum", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{"enum":["red","blue"]}},"required":["a"],"additionalProperties":false}"##)
decode("string enum", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{"type":"string","enum":["red","blue"]}},"required":["a"],"additionalProperties":false}"##)
decode("nested without title", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{"type":"object","properties":{"b":{"type":"number"}},"required":["b"]}},"required":["a"],"additionalProperties":false}"##)
decode("array", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{"type":"array","items":{"type":"integer"}}},"required":["a"],"additionalProperties":false}"##)
decode("format and pattern", ##"{"title":"x","type":"object","x-order":["a","b"],"properties":{"a":{"type":"string","format":"date-time"},"b":{"type":"string","pattern":"^a+$"}},"required":["a","b"],"additionalProperties":false}"##)
decode("ref", ##"{"$defs":{"P":{"type":"object","properties":{"n":{"type":"string"}},"required":["n"]}},"title":"x","type":"object","properties":{"a":{"$ref":"#/$defs/P"}},"required":["a"],"additionalProperties":false}"##)
decode("ref to a property", ##"{"title":"x","type":"object","properties":{"a":{"type":"object","properties":{"n":{"type":"string"}}},"b":{"$ref":"#/properties/a"}},"required":["a"],"additionalProperties":false}"##)
decode("map", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{"type":"object","additionalProperties":{"type":"string"}}},"required":["a"],"additionalProperties":false}"##)
decode("any", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{}},"required":["a"],"additionalProperties":false}"##)
decode("true", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":true},"required":["a"],"additionalProperties":false}"##)
decode("anyOf", ##"{"title":"x","type":"object","x-order":["a"],"properties":{"a":{"anyOf":[{"type":"string"},{"type":"integer"}]}},"required":["a"],"additionalProperties":false}"##)
decode("nonsense", ##"{"title":"x","type":"thing"}"##)
