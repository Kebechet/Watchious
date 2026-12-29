using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Shouldly;
using Watchious.FoundationModels;
using Xunit;

namespace Watchious.Core.Tests;

// The JSON schemas that Microsoft.Extensions.AI makes of C# functions, as FoundationModels.swift gets them.
public sealed class ModelSchemaTests
{
    private enum Unit
    {
        Celsius,
        Fahrenheit,
    }

    [Fact]
    public void FunctionWithoutParameters_IsAnEmptyObject()
    {
        // Act
        var schema = Read(() => "80 %");

        // Assert
        schema.ShouldBe("""{"root":{"name":"call","properties":[]},"types":[]}""");
    }

    [Fact]
    public void Parameters_HaveTheirDescriptionsAndDefaults()
    {
        // Act
        var schema = Read(([Description("The city.")] string city, [Description("How many days.")] int days = 3, bool isLong = false) => "");

        // Assert
        schema.ShouldBe(
            """
            {"root":{"name":"call","properties":[
            {"name":"city","part":{"type":"string"},"description":"The city.","isOptional":false},
            {"name":"days","part":{"type":"integer"},"description":"How many days. (default: 3)","isOptional":true},
            {"name":"isLong","part":{"type":"boolean"},"description":"(default: False)","isOptional":true}
            ]},"types":[]}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public void ParameterThatCanBeNull_IsAChoiceWithNothing()
    {
        // Act
        var schema = Read(([Description("The city.")] string? city, double? size = null) => "");

        // Assert: what can be left out needs no null.
        schema.ShouldBe(
            """
            {"root":{"name":"call","properties":[
            {"name":"city","part":{"reference":"city_or_null"},"isOptional":false},
            {"name":"size","part":{"type":"number"},"isOptional":true}
            ]},"types":[{"name":"city_or_null","description":"The city.","anyOf":[{"type":"string"},{"type":"null"}]}]}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public void Enum_IsAChoiceOfItsNames()
    {
        // Act
        var schema = Read((Unit unit, Unit? other) => "");

        // Assert
        schema.ShouldBe(
            """
            {"root":{"name":"call","properties":[
            {"name":"unit","part":{"reference":"unit"},"isOptional":false},
            {"name":"other","part":{"reference":"other_or_null"},"isOptional":false}
            ]},"types":[
            {"name":"unit","choices":["Celsius","Fahrenheit"]},
            {"name":"other_or_null","anyOf":[{"reference":"other"},{"type":"null"}]},
            {"name":"other","choices":["Celsius","Fahrenheit"]}]}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public void DescriptionOfAChoice_IsWhereTheModelSeesIt()
    {
        // Act
        var schema = Read(([Description("How to say it.")] Unit unit = Unit.Fahrenheit, [Description("More of them.")] Unit[]? others = null) => "");

        // Assert
        schema.ShouldBe(
            """
            {"root":{"name":"call","properties":[
            {"name":"unit","part":{"reference":"unit"},"description":"How to say it. (default: Fahrenheit)","isOptional":true},
            {"name":"others","part":{"type":"array","items":{"reference":"others"}},"description":"More of them.","isOptional":true}
            ]},"types":[
            {"name":"unit","choices":["Celsius","Fahrenheit"]},
            {"name":"others","choices":["Celsius","Fahrenheit"]}]}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public void ChoiceAtTheTop_KeepsItsDescription()
    {
        // Act
        var schema = Read("""{"type":"string","enum":["x","y"],"description":"Which one."}""");

        // Assert
        schema.ShouldBe("""{"root":{"name":"call","description":"Which one.","choices":["x","y"]},"types":[]}""");
    }

    [Fact]
    public void Limits_AreInTheSchemaOrInTheDescription()
    {
        // Act
        var schema = Read((
            [Range(1, 5)] int stars,
            [Range(0.5, 2.5)] double factor,
            [MinLength(1), MaxLength(3)] string[] names,
            [Description("The code."), StringLength(4)] string code,
            DateOnly[] days) => "");

        // Assert
        schema.ShouldBe(
            """
            {"root":{"name":"call","properties":[
            {"name":"stars","part":{"type":"integer","minimum":1,"maximum":5},"isOptional":false},
            {"name":"factor","part":{"type":"number","minimum":0.5,"maximum":2.5},"isOptional":false},
            {"name":"names","part":{"type":"array","items":{"type":"string"},"minimumCount":1,"maximumCount":3},"isOptional":false},
            {"name":"code","part":{"type":"string"},"description":"The code. (maxLength: 4)","isOptional":false},
            {"name":"days","part":{"type":"array","items":{"type":"string"}},"description":"Each item: (format: date)","isOptional":false}
            ]},"types":[]}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public void LimitThatSwiftHasNoNumberFor_IsInTheDescription()
    {
        // Act
        var schema = Read("""{"type":"object","properties":{"a":{"type":"integer","minimum":1,"maximum":9223372036854775807}},"required":["a"]}""");

        // Assert
        schema.ShouldContain("""{"name":"a","part":{"type":"integer","minimum":1},"description":"(maximum: 9223372036854775807)","isOptional":false}""");
    }

    [Fact]
    public void TypeThatRefersToItself_IsThereOnce()
    {
        // Act
        var schema = Read((Place place, Place? other) => "");

        // Assert
        schema.ShouldBe(
            """
            {"root":{"name":"call","properties":[
            {"name":"place","part":{"reference":"place"},"isOptional":false},
            {"name":"other","part":{"reference":"other_or_null"},"isOptional":false}
            ]},"types":[
            {"name":"place","description":"Where it is.","properties":[
            {"name":"name","part":{"type":"string"},"description":"Its name.","isOptional":false},
            {"name":"parts","part":{"type":"array","items":{"reference":"place"}},"description":"Each item: Where it is.","isOptional":false}]},
            {"name":"other_or_null","description":"Where it is.","anyOf":[{"reference":"other"},{"type":"null"}]},
            {"name":"other","properties":[
            {"name":"name","part":{"reference":"name_or_null"},"isOptional":false},
            {"name":"parts","part":{"reference":"parts_or_null"},"isOptional":false}]},
            {"name":"name_or_null","description":"Its name.","anyOf":[{"type":"string"},{"type":"null"}]},
            {"name":"parts_or_null","description":"As array: Each item: Where it is.","anyOf":[{"type":"array","items":{"reference":"other_or_null"}},{"type":"null"}]}]}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public void DerivedTypes_AreAUnionWithTheirDiscriminators()
    {
        // Act
        var schema = Read((Animal animal) => "");

        // Assert
        schema.ShouldBe(
            """
            {"root":{"name":"call","properties":[{"name":"animal","part":{"reference":"animal"},"isOptional":false}]},"types":[
            {"name":"animal","anyOf":[{"reference":"animal2"},{"reference":"animal3"}]},
            {"name":"animal2","properties":[
            {"name":"$type","part":{"reference":"_type"},"isOptional":false},
            {"name":"barks","part":{"type":"boolean"},"isOptional":false}]},
            {"name":"_type","choices":["dog"]},
            {"name":"animal3","properties":[
            {"name":"$type","part":{"reference":"_type2"},"isOptional":false},
            {"name":"lives","part":{"type":"integer"},"isOptional":false}]},
            {"name":"_type2","choices":["cat"]}]}
            """.ReplaceLineEndings(""));
    }

    // Written by hand, or by another tool.
    [Theory]
    [InlineData("""{"$ref":"#/$defs/City"}""", """{"name":"a","part":{"reference":"City"},"isOptional":false}""")]
    [InlineData("""{"$ref":"#/$defs/Mail","description":"Whose."}""", """{"name":"a","part":{"type":"string"},"description":"Whose. (format: email)","isOptional":false}""")]
    [InlineData("""{"$ref":"#/properties/b~1c/items"}""", """{"name":"a","part":{"reference":"b_c"},"isOptional":false}""")]
    [InlineData("""{"enum":["x",null]}""", """{"name":"a_or_null","anyOf":[{"reference":"a"},{"type":"null"}]},{"name":"a","choices":["x"]}""")]
    [InlineData("""{"type":"integer","enum":[1,2]}""", """{"name":"a","part":{"type":"integer"},"description":"(enum: [1,2])","isOptional":false}""")]
    [InlineData("""{"oneOf":[{"type":"string","format":"date"},{"type":"null"}]}""", """{"name":"a","description":"As string: (format: date)","anyOf":[{"type":"string"},{"type":"null"}]}""")]
    [InlineData("""{"$ref":"#/$defs/Size","description":"Yours."}""", """{"name":"a","part":{"reference":"Size"},"description":"Yours. How big.","isOptional":false}""")]
    [InlineData("""{"type":"array","items":{"$ref":"#/$defs/Size"}}""", """{"name":"a","part":{"type":"array","items":{"reference":"Size"}},"description":"Each item: How big.","isOptional":false}""")]
    [InlineData("""{"anyOf":[{"$ref":"#/$defs/Size"},{"type":"integer","description":"In cm."}]}""", """{"name":"a","description":"As Size: How big. As integer: In cm.","anyOf":[{"reference":"Size"},{"type":"integer"}]}""")]
    [InlineData("""{"type":["string","integer"]}""", """{"name":"a","anyOf":[{"type":"string"},{"type":"integer"}]}""")]
    [InlineData("""{"properties":{"x":{"type":"string"}},"additionalProperties":false}""", """{"name":"a","properties":[{"name":"x","part":{"type":"string"},"isOptional":true}]}""")]
    public void OtherWaysToSayIt_AreReadToo(string a, string expected)
    {
        // Act
        var schema = Read(CreateSchema(a));

        // Assert
        schema.ShouldContain(expected, Case.Sensitive);
    }

    [Theory]
    [InlineData("true", "a value of any type (#/properties/a)")]
    [InlineData("""{"description":"Anything."}""", "a value of any type (#/properties/a)")]
    [InlineData("""{"enum":[1,2]}""", "a value of any type (#/properties/a)")]
    [InlineData("""{"type":"array"}""", "a value of any type (#/properties/a/items)")]
    [InlineData("""{"type":"object","additionalProperties":{"type":"integer"}}""", "an object with any properties (#/properties/a)")]
    [InlineData("""{"type":"object"}""", "an object with any properties (#/properties/a)")]
    [InlineData("""{"type":"object","properties":{},"additionalProperties":{"type":"integer"}}""", "an object with any properties (#/properties/a)")]
    [InlineData("""{"type":"date"}""", "the type 'date' (#/properties/a)")]
    [InlineData("""{"allOf":[{"type":"string"}]}""", "'allOf' (#/properties/a)")]
    [InlineData("""{"type":"object","properties":{"b/c":{"type":"string","not":{"const":"x"}}}}""", "'not' (#/properties/a/properties/b~1c)")]
    [InlineData("""{"properties":{"b":{"type":"string"}},"anyOf":[{"type":"object"}]}""", "'properties' beside 'anyOf' (#/properties/a)")]
    [InlineData("""{"$ref":"https://example.com/schema"}""", "a reference to 'https://example.com/schema' (#/properties/a)")]
    [InlineData("""{"$ref":"#/$defs/Nobody"}""", "a reference to '#/$defs/Nobody' (#/properties/a)")]
    [InlineData("""{"$ref":"other.json"}""", "a reference to 'other.json' (#/properties/a)")]
    [InlineData("""{"$ref":"#/required/2"}""", "a reference to '#/required/2' (#/properties/a)")]
    [InlineData("""{"type":"array","items":{"$ref":"#/properties/a"}}""", "a list of itself (#/properties/a)")]
    public void WhatApplesSchemasDoNotKnow_ThrowsWithItsPlace(string a, string expected)
    {
        // Act
        Action read = () => Read(CreateSchema(a));

        // Assert
        read.ShouldThrow<NotSupportedException>().Message.ShouldBe(
            $"Private Cloud Compute can't use the JSON schema of the function call, as Apple's schemas don't know {expected}.");
    }

    [Fact]
    public void ObjectWithoutProperties_IsForAFunctionWithoutParameters()
    {
        // Act
        var schema = Read("""{"type":"object"}""");

        // Assert
        schema.ShouldBe("""{"root":{"name":"call","properties":[]},"types":[]}""");
    }

    [Fact]
    public void SchemaOfSomethingElseThanAnObject_Throws()
    {
        // Act
        Action read = () => Read("""{"type":"string"}""");

        // Assert
        read.ShouldThrow<NotSupportedException>().Message.ShouldContain("anything but an object at the top (#)");
    }

    private static string CreateSchema(string a)
    {
        return """
            {"type":"object","properties":{"a":THE_SCHEMA,"b/c":{"type":"array","items":{"type":"object","properties":{}}}},"required":["a","b/c"],
            "$defs":{"City":{"type":"object","properties":{}},"Mail":{"type":"string","format":"email"},"Size":{"enum":["s","m"],"description":"How big."}}}
            """.Replace("THE_SCHEMA", a);
    }

    private static string Read(Delegate function)
    {
        return Read(AIFunctionFactory.Create(function, "call").JsonSchema);
    }

    private static string Read(string schema)
    {
        return Read(JsonDocument.Parse(schema).RootElement);
    }

    private static string Read(JsonElement schema)
    {
        var request = new ModelRequest("", [], null) { Tools = [new ModelTool("", "", ModelSchemaReader.Read(schema, "call", "the function call"))] };
        var json = Regex.Unescape(AppleModelMessages.Write(request));
        return json[(json.IndexOf("\"parameters\":", StringComparison.Ordinal) + 13)..^3];
    }

    [Description("Where it is.")]
    internal sealed record Place([property: Description("Its name.")] string Name, Place[] Parts);

    [JsonPolymorphic]
    [JsonDerivedType(typeof(Dog), "dog")]
    [JsonDerivedType(typeof(Cat), "cat")]
    internal abstract record Animal;

    internal sealed record Dog(bool Barks) : Animal;

    internal sealed record Cat(int Lives) : Animal;
}
