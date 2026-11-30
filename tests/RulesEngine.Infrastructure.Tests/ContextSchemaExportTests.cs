using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RulesEngine.Application.Contexts;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>The exported context schema drives the field picker and the condition type checks.</summary>
public sealed class ContextSchemaExportTests
{
    private const string Colors = """ "enum": ["Red", "Green", "deep-blue"] """;
    private const string NullableColors = """ "enum": ["Red", "Green", "deep-blue", null] """;

    private static readonly JsonObject Schema = Export(typeof(EveryField));

    [Theory]
    [InlineData("text", """{ "type": "string" }""")]
    [InlineData("optionalText", """{ "type": ["string", "null"] }""")]
    [InlineData("flag", """{ "type": "boolean" }""")]
    [InlineData("maybeFlag", """{ "type": ["boolean", "null"] }""")]
    [InlineData("small", """{ "type": "integer" }""")]
    [InlineData("whole", """{ "type": "integer" }""")]
    [InlineData("maybeWhole", """{ "type": ["integer", "null"] }""")]
    [InlineData("big", """{ "type": "integer" }""")]
    [InlineData("amount", """{ "type": "number" }""")]
    [InlineData("maybeAmount", """{ "type": ["number", "null"] }""")]
    [InlineData("ratio", """{ "type": "number" }""")]
    [InlineData("date", """{ "type": "string", "format": "date" }""")]
    [InlineData("maybeDate", """{ "type": ["string", "null"], "format": "date" }""")]
    [InlineData("moment", """{ "type": "string", "format": "date-time" }""")]
    [InlineData("maybeMoment", """{ "type": ["string", "null"], "format": "date-time" }""")]
    [InlineData("localMoment", """{ "type": "string", "format": "date-time" }""")]
    [InlineData("reference", """{ "type": "string", "format": "uuid" }""")]
    [InlineData("tags", """{ "type": "array", "items": { "type": "string" } }""")]
    [InlineData("counts", """{ "type": "object", "additionalProperties": { "type": "integer" } }""")]
    [InlineData("looseWhole", """{ "type": "integer" }""")]
    [InlineData("looseAmount", """{ "type": ["number", "null"] }""")]
    [InlineData("namedRatio", """{ "type": "number" }""")]
    public void A_field_is_exported_with_its_type(string field, string expected) =>
        AssertSchema(expected, Property(Schema, field));

    [Theory]
    [InlineData("color", """{ "type": "string", """ + Colors + " }")]
    [InlineData("maybeColor", """{ "type": ["string", "null"], """ + NullableColors + " }")]
    [InlineData("colors", """{ "type": "array", "items": { "type": "string", """ + Colors + " } }")]
    public void An_enum_is_a_string_with_its_names(string field, string expected) =>
        AssertSchema(expected, Property(Schema, field));

    [Fact]
    public void A_nested_object_lists_its_required_fields() =>
        AssertSchema(
            """
            { "type": "object",
              "properties": { "city": { "type": "string" }, "zip": { "type": ["string", "null"] } },
              "required": ["city"] }
            """,
            Property(Schema, "address"));

    [Fact]
    public void A_nullable_nested_object_has_null_in_its_type() =>
        AssertSchema(
            """
            { "type": ["object", "null"],
              "properties": { "city": { "type": "string" }, "zip": { "type": ["string", "null"] } },
              "required": ["city"] }
            """,
            Property(Schema, "previousAddress"));

    [Fact]
    public void Loose_numbers_in_a_nested_type_have_no_string_alternative() =>
        AssertSchema(
            """{ "type": "object", "properties": { "value": { "type": "integer" } } }""",
            Property(Schema, "loose"));

    [Fact]
    public void The_root_is_a_non_null_object_with_its_required_fields()
    {
        Assert.Equal("object", Schema["type"]!.GetValue<string>());
        Assert.Equal(["text", "address"], Schema["required"]!.AsArray().Select(name => name!.GetValue<string>()));
    }

    [Fact]
    public void A_member_that_binding_never_reads_is_not_a_field()
    {
        Assert.False(Schema["properties"]!.AsObject().ContainsKey("computed"));
        Assert.False(Schema["properties"]!.AsObject().ContainsKey("ignored"));
    }

    [Fact]
    public void A_reference_in_a_recursive_type_never_points_into_a_member_that_was_left_out()
    {
        var schema = Export(typeof(Chain));

        // The computed member comes first, so it is where the exporter would first describe the type.
        AssertSchema(
            """{ "type": ["object", "null"], "properties": { "next": { "$ref": "#/properties/next" } } }""",
            Property(schema, "next"));
    }

    [Fact]
    public void A_get_only_member_set_through_the_constructor_is_a_field() =>
        AssertSchema("""{ "type": "integer" }""", Property(Export(typeof(Immutable)), "size"));

    [Theory]
    [InlineData("shape", "\"object\"")]
    [InlineData("maybeShape", """["object", "null"]""")]
    public void A_polymorphic_field_lists_its_variants_under_any_of_and_has_no_properties(string field, string type)
    {
        var schema = Property(Export(typeof(Drawing)), field).AsObject();

        Assert.Equal(["anyOf", "required", "type"], schema.Select(member => member.Key).Order(StringComparer.Ordinal));
        AssertSchema("""["kind"]""", schema["required"]!);
        AssertSchema(type, schema["type"]!);
        AssertSchema(
            """
            [ { "properties": { "kind": { "const": "circle" }, "radius": { "type": "integer" } } } ]
            """,
            schema["anyOf"]!);
    }

    [Fact]
    public void Each_export_returns_new_nodes() =>
        Assert.NotSame(Export(typeof(EveryField)), Export(typeof(EveryField)));

    private static JsonObject Export(Type type) =>
        new JsonRuleSchemaProvider().DescribeContext(new ContextSchemaDescriptor("fake", "Fake", type)).AsObject();

    private static JsonNode Property(JsonObject schema, string name) => schema["properties"]![name]!;

    private static void AssertSchema(string expected, JsonNode actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), actual.ToJsonString());

    private enum Color
    {
        Red,
        Green,

        [JsonStringEnumMemberName("deep-blue")]
        Blue,
    }

    private sealed record Chain
    {
        public Chain? Last => Next?.Last ?? Next;

        public Chain? Next { get; init; }
    }

    private sealed class Immutable(int size)
    {
        public int Size { get; } = size;
    }

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(Circle), "circle")]
    private abstract record Shape;

    private sealed record Circle : Shape
    {
        public int Radius { get; init; }
    }

    private sealed record Drawing
    {
        public Shape Shape { get; init; } = new Circle();

        public Shape? MaybeShape { get; init; }
    }

    private sealed record Address
    {
        public required string City { get; init; }

        public string? Zip { get; init; }
    }

    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    private sealed record Loose
    {
        public int Value { get; init; }
    }

    private sealed record EveryField
    {
        public required string Text { get; init; }

        public string? OptionalText { get; init; }

        public bool Flag { get; init; }

        public bool? MaybeFlag { get; init; }

        public byte Small { get; init; }

        public int Whole { get; init; }

        public int? MaybeWhole { get; init; }

        public long Big { get; init; }

        public decimal Amount { get; init; }

        public decimal? MaybeAmount { get; init; }

        public double Ratio { get; init; }

        public DateOnly Date { get; init; }

        public DateOnly? MaybeDate { get; init; }

        public DateTimeOffset Moment { get; init; }

        public DateTimeOffset? MaybeMoment { get; init; }

        public DateTime LocalMoment { get; init; }

        public Guid Reference { get; init; }

        public Color Color { get; init; }

        public Color? MaybeColor { get; init; }

        public IReadOnlyList<Color> Colors { get; init; } = [];

        public IReadOnlyList<string> Tags { get; init; } = [];

        public IReadOnlyDictionary<string, int> Counts { get; init; } = new Dictionary<string, int>();

        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public int LooseWhole { get; init; }

        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public decimal? LooseAmount { get; init; }

        [JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
        public double NamedRatio { get; init; }

        public required Address Address { get; init; }

        public Address? PreviousAddress { get; init; }

        public Loose Loose { get; init; } = new();

        public string Computed => Text;

        [JsonIgnore]
        public string? Ignored { get; init; }
    }
}
