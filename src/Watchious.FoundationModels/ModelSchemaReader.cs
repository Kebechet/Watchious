using System.Text.Json;
using System.Text.RegularExpressions;

namespace Watchious.FoundationModels;

// Reads a JSON schema, such as Microsoft.Extensions.AI makes of C# types. Apple's schema can say less than JSON Schema can.
internal sealed partial class ModelSchemaReader
{
    private const string Nothing = "null";

    // The largest whole number up to which a double has them all.
    private const double LargestInteger = 9007199254740991;

    // Without one of these, the model could answer something that the schema forbids.
    private static readonly string[] NotSupported =
    [
        "allOf", "not", "if", "prefixItems", "contains", "patternProperties", "propertyNames", "dependentRequired", "dependentSchemas",
    ];

    // Apple's schema has no place for these limits, but the model can read them in the description.
    private static readonly string[] Limits =
    [
        "format", "pattern", "minLength", "maxLength", "exclusiveMinimum", "exclusiveMaximum", "multipleOf", "uniqueItems", "contentEncoding",
        "default",
    ];

    private readonly JsonElement _root;
    private readonly string _owner;
    private readonly List<ModelType> _types = [];
    private readonly HashSet<string> _names = [];

    // By their place in the schema, such as "#/properties/city". Null while the part is being read and has no name yet.
    private readonly Dictionary<string, ModelPart?> _parts = [];

    private ModelSchemaReader(JsonElement root, string owner)
    {
        _root = root;
        _owner = owner;
    }

    // The owner is for the exceptions: whose schema it is.
    public static ModelSchema Read(JsonElement schema, string name, string owner)
    {
        var reader = new ModelSchemaReader(schema, owner);
        var root = reader.ReadPart(schema, "#", name, isOptional: true);
        if (root.Reference is null)
        {
            throw reader.CreateException("anything but an object at the top", "#");
        }

        var types = reader._types.ToLookup(type => type.Name == root.Reference);
        var top = types[true].Single();
        return new ModelSchema(top with { Description = Join(root.Description, top.Description) }, [.. types[false]]);
    }

    // What is optional can be left out, so it needs no null.
    private ModelPart ReadPart(JsonElement schema, string place, string name, bool isOptional = false)
    {
        if (_parts.TryGetValue(place, out var known))
        {
            return known ?? throw CreateException("a list of itself", place);
        }

        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw CreateException("a value of any type", place);
        }

        var notSupported = Array.Find(NotSupported, word => schema.TryGetProperty(word, out _));
        if (notSupported is not null)
        {
            throw CreateException($"'{notSupported}'", place);
        }

        _parts[place] = null;
        var part = schema.TryGetProperty("$ref", out var reference)
            ? ReadReference(schema, reference.GetString() ?? "", place, name, isOptional)
            : ReadValue(schema, place, name, isOptional);
        _parts[place] = part;
        return part;
    }

    private ModelPart ReadReference(JsonElement schema, string target, string place, string name, bool isOptional)
    {
        var part = ReadPart(Find(target, place), target, GetNameOf(target) ?? name, isOptional);
        return part with { Description = Join(Describe(schema), part.Description) };
    }

    private ModelPart ReadValue(JsonElement schema, string place, string name, bool isOptional)
    {
        var types = ReadTypes(schema);
        var description = Describe(schema);
        if (types.SequenceEqual([Nothing]))
        {
            return new ModelPart { Type = Nothing };
        }

        return types.Remove(Nothing) && !isOptional
            ? AddUnion(place, name + "_or_null", description, () => [ReadValue(schema, place, name, types, null), new ModelPart { Type = Nothing }])
            : ReadValue(schema, place, name, types, description);
    }

    private ModelPart ReadValue(JsonElement schema, string place, string name, List<string> types, string? description)
    {
        var choices = ReadChoices(schema);
        if (choices is not null)
        {
            // On the part and not on the type: watchOS writes the choices into the property that has them, and drops the type's description.
            return AddType(place, name, type => type with { Choices = choices }) with { Description = description };
        }

        var union = Array.Find(["anyOf", "oneOf"], word => schema.TryGetProperty(word, out _));
        if (union is not null)
        {
            if (schema.TryGetProperty("properties", out _))
            {
                throw CreateException($"'properties' beside '{union}'", place);
            }

            var options = schema.GetProperty(union).EnumerateArray();
            return AddUnion(place, name, description, () => [.. options.Select((option, index) => ReadPart(option, $"{place}/{union}/{index}", name))]);
        }

        return types.Count switch
        {
            0 => throw CreateException("a value of any type", place),
            1 => ReadType(schema, place, name, types[0], description),
            _ => AddUnion(place, name, description, () => [.. types.Select(type => ReadType(schema, place, name, type, null))]),
        };
    }

    private ModelPart ReadType(JsonElement schema, string place, string name, string type, string? description)
    {
        switch (type)
        {
            case "object":
                return AddType(place, name, added => added with { Description = description, Properties = ReadProperties(schema, place) });
            case "array":
                var items = ReadPart(schema.TryGetProperty("items", out var item) ? item : default, $"{place}/items", name);
                return new ModelPart
                {
                    Type = type,
                    Items = items,
                    MinimumCount = (int?)ReadNumber(schema, "minItems"),
                    MaximumCount = (int?)ReadNumber(schema, "maxItems"),
                    Description = Join(description, items.Description is null ? null : $"Each item: {items.Description}"),
                };
            case "integer" or "number":
                return new ModelPart
                {
                    Type = type,
                    Minimum = ReadNumber(schema, "minimum"),
                    Maximum = ReadNumber(schema, "maximum"),
                    Description = description,
                };
            case "string" or "boolean":
                return new ModelPart { Type = type, Description = description };
            default:
                throw CreateException($"the type '{type}'", place);
        }
    }

    private List<ModelProperty> ReadProperties(JsonElement schema, string place)
    {
        var hasProperties = schema.TryGetProperty("properties", out var properties);
        var hasOthers = schema.TryGetProperty("additionalProperties", out var others) && others.ValueKind == JsonValueKind.Object;
        if (hasOthers || (!hasProperties && place != "#"))
        {
            throw CreateException("an object with any properties", place);
        }

        var required = ReadTexts(schema, "required");
        var all = new List<ModelProperty>();
        foreach (var property in hasProperties ? properties.EnumerateObject() : default)
        {
            // A constant tells the types of a union apart. In the schema of a C# type, only the union itself says that it is required.
            var isConstant = property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty("const", out _);
            var isOptional = !isConstant && !required.Contains(property.Name);
            var part = ReadPart(property.Value, $"{place}/properties/{Escape(property.Name)}", property.Name, isOptional);
            all.Add(new ModelProperty(property.Name, part) { Description = part.Description, IsOptional = isOptional });
        }

        return all;
    }

    // The name is known before the rest is read, as a type can refer to itself.
    private ModelPart AddType(string place, string name, Func<ModelType, ModelType> read)
    {
        var type = new ModelType(TakeName(name));
        var part = new ModelPart { Reference = type.Name };
        _parts[place] ??= part;
        var index = _types.Count;
        _types.Add(type);
        _types[index] = read(type);
        return part;
    }

    private ModelPart AddUnion(string place, string name, string? description, Func<IReadOnlyList<ModelPart>> read)
    {
        return AddType(place, name, type =>
        {
            var options = read();
            var descriptions = options.Where(option => option.Description is not null).Select(option => $"As {option.Type ?? option.Reference}: {option.Description}");
            return type with { Description = Join([description, .. descriptions]), AnyOf = options };
        });
    }

    private string TakeName(string name)
    {
        var letters = NotInNames().Replace(name, "_");
        var free = letters;
        for (var number = 2; !_names.Add(free); number++)
        {
            free = $"{letters}{number}";
        }

        return free;
    }

    private static List<string> ReadTypes(JsonElement schema)
    {
        if (schema.TryGetProperty("type", out var type))
        {
            return type.ValueKind == JsonValueKind.Array ? ReadTexts(schema, "type") : [type.GetString() ?? ""];
        }

        if (schema.TryGetProperty("properties", out _))
        {
            return ["object"];
        }

        var canBeNull = schema.TryGetProperty("enum", out var values) && values.EnumerateArray().Any(value => value.ValueKind == JsonValueKind.Null);
        return ReadChoices(schema) is null ? [] : canBeNull ? ["string", Nothing] : ["string"];
    }

    private static List<string>? ReadChoices(JsonElement schema)
    {
        if (schema.TryGetProperty("const", out var constant))
        {
            return constant.ValueKind == JsonValueKind.String ? [constant.GetString()!] : null;
        }

        if (!schema.TryGetProperty("enum", out var values))
        {
            return null;
        }

        var choices = values.EnumerateArray().Where(value => value.ValueKind != JsonValueKind.Null).ToList();
        return choices.TrueForAll(choice => choice.ValueKind == JsonValueKind.String) ? choices.ConvertAll(choice => choice.GetString()!) : null;
    }

    private static List<string> ReadTexts(JsonElement schema, string word)
    {
        return schema.TryGetProperty(word, out var texts) ? [.. texts.EnumerateArray().Select(text => text.GetString() ?? "")] : [];
    }

    private static double? ReadNumber(JsonElement schema, string word)
    {
        var hasNumber = schema.TryGetProperty(word, out var value);
        return hasNumber && Math.Abs(value.GetDouble()) <= LargestInteger ? value.GetDouble() : null;
    }

    private static string? Describe(JsonElement schema)
    {
        var limits = Limits.Where(word => schema.TryGetProperty(word, out var value) && value.ValueKind != JsonValueKind.Null).ToList();
        limits.AddRange(new[] { "minimum", "maximum" }.Where(word => schema.TryGetProperty(word, out _) && ReadNumber(schema, word) is null));
        if (ReadChoices(schema) is null)
        {
            limits.AddRange(new[] { "const", "enum" }.Where(word => schema.TryGetProperty(word, out _)));
        }

        var description = schema.TryGetProperty("description", out var text) ? text.GetString() : null;
        return Join([description, .. limits.Select(word => $"({word}: {schema.GetProperty(word)})")]);
    }

    private static string? Join(params string?[] texts)
    {
        var joined = string.Join(' ', texts.Where(text => !string.IsNullOrEmpty(text)));
        return joined.Length == 0 ? null : joined;
    }

    // A JSON pointer: https://datatracker.ietf.org/doc/html/rfc6901
    private JsonElement Find(string target, string place)
    {
        var found = _root;
        if (!target.StartsWith('#'))
        {
            throw CreateException($"a reference to '{target}'", place);
        }

        foreach (var name in Split(target))
        {
            var isInList = found.ValueKind == JsonValueKind.Array;
            var isNumber = int.TryParse(name, out var index);
            var isFound = isInList
                ? isNumber && index < found.GetArrayLength()
                : found.ValueKind == JsonValueKind.Object && found.TryGetProperty(name, out _);
            if (!isFound)
            {
                throw CreateException($"a reference to '{target}'", place);
            }

            found = isInList ? found[index] : found.GetProperty(name);
        }

        return found;
    }

    // The property or the definition that a reference leads to.
    private static string? GetNameOf(string target)
    {
        var names = Split(target);
        var index = Array.FindLastIndex(names, name => name is "properties" or "$defs" or "definitions");
        return index >= 0 && index + 1 < names.Length ? names[index + 1] : null;
    }

    private static string[] Split(string target)
    {
        return Array.ConvertAll(target.Split('/')[1..], name => Uri.UnescapeDataString(name).Replace("~1", "/").Replace("~0", "~"));
    }

    private static string Escape(string name)
    {
        return name.Replace("~", "~0").Replace("/", "~1");
    }

    private NotSupportedException CreateException(string what, string place)
    {
        return new NotSupportedException($"Private Cloud Compute can't use the JSON schema of {_owner}, as Apple's schemas don't know {what} ({place}).");
    }

    [GeneratedRegex(@"[^\p{L}\p{Nd}_]")]
    private static partial Regex NotInNames();
}
