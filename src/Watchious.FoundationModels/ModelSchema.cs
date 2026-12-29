using System.Text.Json.Serialization;

namespace Watchious.FoundationModels;

// A JSON schema in the terms of Apple's DynamicGenerationSchema, which FoundationModels.swift makes of it: a type, and those that it refers to.
internal sealed record ModelSchema(ModelType Root, IReadOnlyList<ModelType> Types);

// It has either properties, or texts to choose from, or parts of which one fits.
internal sealed record ModelType(string Name)
{
    public string? Description { get; init; }

    public IReadOnlyList<ModelProperty>? Properties { get; init; }

    public IReadOnlyList<string>? Choices { get; init; }

    public IReadOnlyList<ModelPart>? AnyOf { get; init; }
}

internal sealed record ModelProperty(string Name, ModelPart Part)
{
    public string? Description { get; init; }

    public bool IsOptional { get; init; }
}

internal sealed record ModelPart
{
    // "string", "integer", "number", "boolean", "null" or "array", unless there is a Reference.
    public string? Type { get; init; }

    // The name of a ModelType.
    public string? Reference { get; init; }

    public double? Minimum { get; init; }

    public double? Maximum { get; init; }

    // The rest is for an array.
    public ModelPart? Items { get; init; }

    public int? MinimumCount { get; init; }

    public int? MaximumCount { get; init; }

    // Only types and properties have one in Apple's schema, so the one around the part takes it over.
    [JsonIgnore]
    public string? Description { get; init; }
}
