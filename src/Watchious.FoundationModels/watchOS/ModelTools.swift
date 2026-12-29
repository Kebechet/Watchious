import Foundation
import FoundationModels

// The app's functions for Apple's model. C# calls them, not the framework.

// ModelTool in C#.
struct WatchiousModelTool: Decodable {
    let name: String
    let description: String
    let parameters: WatchiousModelSchema
}

// ModelSchema in C#.
struct WatchiousModelSchema: Decodable {
    struct NamedType: Decodable {
        let name: String
        let description: String?
        let properties: [Property]?
        let choices: [String]?
        let anyOf: [Part]?

        var schema: DynamicGenerationSchema {
            if let properties {
                return DynamicGenerationSchema(name: name, description: description, properties: properties.map(\.schema))
            }
            if let choices {
                return DynamicGenerationSchema(name: name, description: description, anyOf: choices)
            }
            return DynamicGenerationSchema(name: name, description: description, anyOf: (anyOf ?? []).map(\.schema))
        }
    }

    struct Property: Decodable {
        let name: String
        let part: Part
        let description: String?
        let isOptional: Bool

        var schema: DynamicGenerationSchema.Property {
            DynamicGenerationSchema.Property(name: name, description: description, schema: part.schema, isOptional: isOptional)
        }
    }

    // A class, as it can be in itself.
    final class Part: Decodable, Sendable {
        let type: String?
        let reference: String?
        let minimum: Double?
        let maximum: Double?
        let items: Part?
        let minimumCount: Int?
        let maximumCount: Int?

        var schema: DynamicGenerationSchema {
            if let reference {
                return DynamicGenerationSchema(referenceTo: reference)
            }
            if let items {
                return DynamicGenerationSchema(arrayOf: items.schema, minimumElements: minimumCount, maximumElements: maximumCount)
            }
            switch type {
            case "integer":
                let limits = [minimum.map { GenerationGuide<Int>.minimum(Int($0.rounded(.up))) }, maximum.map { .maximum(Int($0.rounded(.down))) }]
                return DynamicGenerationSchema(type: Int.self, guides: limits.compactMap { $0 })
            case "number":
                let limits = [minimum.map { GenerationGuide<Double>.minimum($0) }, maximum.map { .maximum($0) }]
                return DynamicGenerationSchema(type: Double.self, guides: limits.compactMap { $0 })
            case "boolean":
                return DynamicGenerationSchema(type: Bool.self)
            case "null":
                return .null
            default:
                return DynamicGenerationSchema(type: String.self)
            }
        }
    }

    let root: NamedType
    let types: [NamedType]

    func makeSchema() throws -> GenerationSchema {
        try GenerationSchema(root: root.schema, dependencies: types.map(\.schema))
    }
}

// Ends the answer instead of returning something. AppleModel.cs gives the calls to the app, which asks again with the results.
// The framework calls the tools only when the model has said everything, so no call is missing then.
struct WatchiousTool: Tool {
    struct Called: Error {
    }

    let name: String
    let description: String
    let parameters: GenerationSchema
    let onCall: @Sendable () -> Void

    init(_ tool: WatchiousModelTool, onCall: @escaping @Sendable () -> Void) throws {
        name = tool.name
        description = tool.description
        parameters = try tool.parameters.makeSchema()
        self.onCall = onCall
    }

    func call(arguments: GeneratedContent) async throws -> String {
        onCall()
        throw Called()
    }
}
