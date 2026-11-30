using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Rules;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>Input and parameter shapes a rule author may reasonably write.</summary>
public sealed class TypeShapeTests
{
    [Theory]
    [InlineData(typeof(MemberConverter), """{ "color": "green" }""")]
    [InlineData(typeof(MemberNumberHandling), """{ "value": "34", "values": ["1", "2"] }""")]
    [InlineData(typeof(TypeNumberHandling), """{ "value": "34", "nested": { "name": "a" } }""")]
    public void Member_level_serializer_settings_are_honoured(Type type, string json)
    {
        AssertContextBinds(type, json);
        AssertParametersBind(type, json);
    }

    [Theory]
    [InlineData(typeof(MemberConverter), """{ "color": "SECRET" }""", "color")]
    [InlineData(typeof(MemberNumberHandling), """{ "value": "SECRET", "values": [] }""", "value")]
    [InlineData(typeof(TypeNumberHandling), """{ "value": 1, "nested": { } }""", "nested.name")]
    public void Member_level_serializer_settings_still_report_the_field(Type type, string json, string field) =>
        AssertContextError(type, json, field);

    [Fact]
    public void A_converted_member_does_not_break_the_report_of_another_bad_parameter()
    {
        var binding = BindParameters(typeof(ConvertedAndLimited), """{ "color": "green", "limit": "x" }""");

        Assert.StartsWith("limit: ", Assert.Single(binding.Errors), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "shape": { "kind": "circle", "radius": 1 } }""")]
    [InlineData("""{ "shape": { "radius": 1, "kind": "circle" } }""")]
    public void A_polymorphic_member_binds_with_the_discriminator_anywhere(string json)
    {
        var context = AssertContextBinds(typeof(Drawing), json);
        var parameters = AssertParametersBind(typeof(Drawing), json);

        Assert.Equal(new Drawing { Shape = new Circle { Radius = 1 } }, context);
        Assert.Equal(context, parameters);
    }

    [Theory]
    [InlineData("""{ "shape": { "kind": "circle" } }""", "shape.radius")]
    [InlineData("""{ "shape": { "kind": "circle", "radius": "SECRET" } }""", "shape.radius")]
    [InlineData("""{ "shape": { "kind": "SECRET", "radius": 1 } }""", "shape.kind")]
    [InlineData("""{ "shape": { "radius": 1 } }""", "shape.kind")]
    [InlineData("""{ "shape": 5 }""", "shape")]
    public void A_bad_polymorphic_member_reports_the_field(string json, string field) =>
        AssertContextError(typeof(Drawing), json, field);

    [Fact]
    public void An_unknown_field_of_a_polymorphic_parameter_is_an_error()
    {
        var binding = BindParameters(
            typeof(Drawing), """{ "shape": { "kind": "circle", "radius": 1, "radios": 2 } }""");

        Assert.Equal("shape.radios: is not a known field", Assert.Single(binding.Errors));
    }

    [Fact]
    public void A_dictionary_of_objects_binds()
    {
        var bound = (Directory)AssertContextBinds(typeof(Directory), """{ "people": { "k": { "name": "a" } } }""");

        Assert.Equal("a", bound.People["k"].Name);
    }

    [Theory]
    [InlineData("""{ "people": { "SECRET": null } }""", "people.*", "must not be null")]
    [InlineData("""{ "people": { "SECRET": { } } }""", "people.*.name", "is required")]
    [InlineData("""{ "people": { "SECRET": { "name": null } } }""", "people.*.name", "must not be null")]
    [InlineData("""{ "people": [] }""", "people", "must be a JSON object")]
    public void Dictionary_values_are_checked_without_repeating_keys(string json, string field, string message) =>
        Assert.Equal(message, AssertContextError(typeof(Directory), json, field).Message);

    [Fact]
    public void A_bad_dictionary_key_is_reported_on_the_dictionary() =>
        AssertContextError(typeof(Scores), """{ "byYear": { "SECRET": 1 } }""", "byYear");

    [Fact]
    public void A_populated_get_only_member_is_checked()
    {
        const string Json = """{ "items": [ { } ] }""";

        AssertContextError(typeof(Populated), Json, "items[0].name");
        Assert.Equal("items[0].name: is required", Assert.Single(BindParameters(typeof(Populated), Json).Errors));
    }

    private static object AssertContextBinds(Type type, string json)
    {
        var binding = BindContext(type, json);

        Assert.Empty(binding.Errors);
        return binding.Inputs[type];
    }

    private static ContextError AssertContextError(Type type, string json, string field)
    {
        var error = Assert.Single(BindContext(type, json).Errors);

        Assert.Equal(field, error.Field);
        Assert.DoesNotContain("SECRET", error.Message, StringComparison.Ordinal);
        return error;
    }

    private static object AssertParametersBind(Type type, string json)
    {
        var binding = BindParameters(type, json);

        Assert.Empty(binding.Errors);
        return binding.Value!;
    }

    private static ContextBinding BindContext(Type type, string json) =>
        new JsonContextBinder().Bind(JsonElement.Parse(json), [new InputRequirement(type, ["fake"])]);

    private static ParameterBinding BindParameters(Type type, string json) =>
        new JsonParameterBinder().Bind(
            new RuleDescriptor(
                "fake", "fake", typeof(object), typeof(object), type, (_, _, _) => default, "fake", false, "fake"),
            JsonElement.Parse(json));

    private enum Color
    {
        Red,
        Green,
    }

    private sealed record MemberConverter
    {
        [JsonConverter(typeof(JsonStringEnumConverter<Color>))]
        public required Color Color { get; init; }
    }

    private sealed record ConvertedAndLimited
    {
        [JsonConverter(typeof(JsonStringEnumConverter<Color>))]
        [EnumDataType(typeof(Color))]
        public required Color Color { get; init; }

        public required int Limit { get; init; }
    }

    private sealed record MemberNumberHandling
    {
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public required int Value { get; init; }

        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public required IReadOnlyList<int> Values { get; init; }
    }

    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    private sealed record TypeNumberHandling
    {
        public required int Value { get; init; }

        public required Person Nested { get; init; }
    }

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(Circle), "circle")]
    private abstract record Shape;

    private sealed record Circle : Shape
    {
        public required int Radius { get; init; }
    }

    private sealed record Drawing
    {
        public required Shape Shape { get; init; }
    }

    private sealed record Person
    {
        public required string Name { get; init; }
    }

    private sealed record Directory
    {
        public required IReadOnlyDictionary<string, Person> People { get; init; }
    }

    private sealed record Scores
    {
        public required IReadOnlyDictionary<int, int> ByYear { get; init; }
    }

    private sealed record Populated
    {
        [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
        public List<Person> Items { get; } = [];
    }
}
