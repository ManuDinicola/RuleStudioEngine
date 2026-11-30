using System.Text.Json;
using System.Text.Json.Serialization;
using RulesEngine.Application.Contexts;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>A context writes an enum as one of its names.</summary>
public sealed class EnumBindingTests
{
    [Theory]
    [InlineData("""{ "color": "Green" }""")]
    [InlineData("""{ "color": "green" }""")]
    public void An_enum_binds_from_its_name(string json) =>
        Assert.Equal(Color.Green, Bind(json).Color);

    [Fact]
    public void A_nullable_enum_binds_from_null_or_a_name()
    {
        Assert.Null(Bind("""{ "maybe": null }""").Maybe);
        Assert.Equal(Color.Blue, Bind("""{ "maybe": "Blue" }""").Maybe);
    }

    [Fact]
    public void An_enum_list_binds_from_names_and_nullable_items_from_null()
    {
        var bound = Bind("""{ "colors": ["Red", "blue"], "maybes": [null, "Green"] }""");

        Assert.Equal([Color.Red, Color.Blue], bound.Colors);
        Assert.Equal([null, Color.Green], bound.Maybes);
    }

    [Theory]
    [InlineData("""{ "color": 1 }""", "color")]
    [InlineData("""{ "color": "1" }""", "color")]
    [InlineData("""{ "color": "purple" }""", "color")]
    [InlineData("""{ "color": null }""", "color")]
    [InlineData("""{ "maybe": 1 }""", "maybe")]
    [InlineData("""{ "maybe": "purple" }""", "maybe")]
    [InlineData("""{ "colors": [1] }""", "colors[0]")]
    [InlineData("""{ "colors": ["Red", null] }""", "colors[1]")]
    [InlineData("""{ "maybes": ["Red", 1] }""", "maybes[1]")]
    public void A_value_that_is_not_a_name_is_rejected(string json, string field) =>
        AssertError(json, field);

    // The converter would read the first as the undefined value 3 and the second as Green.
    [Theory]
    [InlineData("Green,Blue")]
    [InlineData("Red, Green")]
    public void Combined_names_are_rejected_wherever_the_enum_is(string value)
    {
        AssertError($$"""{ "color": "{{value}}" }""", "color");
        AssertError($$"""{ "maybe": "{{value}}" }""", "maybe");
        AssertError($$"""{ "colors": ["Red", "{{value}}"] }""", "colors[1]");
        AssertError($$"""{ "maybes": ["{{value}}"] }""", "maybes[0]");
        AssertError($$"""{ "byName": { "k": "{{value}}" } }""", "byName.*");
        AssertError($$"""{ "byColor": { "{{value}}": 1 } }""", "byColor");
        AssertError($$"""{ "converted": "{{value}}" }""", "converted");
        AssertError($$"""{ "loose": { "color": "{{value}}" } }""", "loose.color");
        AssertError($$"""{ "loose": { "colors": ["{{value}}"] } }""", "loose.colors");
        AssertError($$"""{ "loose": { "byName": { "k": "{{value}}" } } }""", "loose.byName");
    }

    [Fact]
    public void A_flags_enum_accepts_combined_names() =>
        Assert.Equal(Access.Read | Access.Write, Bind("""{ "access": "Read, Write" }""").Access);

    [Fact]
    public void A_converter_declared_on_the_enum_type_is_honoured()
    {
        Assert.Equal(Level.High, Bind("""{ "level": 1 }""").Level);
        AssertError("""{ "level": "High" }""", "level");
        AssertSchema("""{ "type": "integer" }""", "level");
    }

    [Fact]
    public void A_converter_of_the_rule_author_may_read_a_comma()
    {
        Assert.Equal(Mood.Calm, Bind("""{ "mood": "calm, mostly" }""").Mood);
    }

    private static Painted Bind(string json)
    {
        var binding = BindContext(json);

        Assert.Empty(binding.Errors);
        return (Painted)binding.Inputs[typeof(Painted)];
    }

    private static void AssertError(string json, string field) =>
        Assert.Equal(field, Assert.Single(BindContext(json).Errors).Field);

    private static ContextBinding BindContext(string json) =>
        new JsonContextBinder().Bind(JsonElement.Parse(json), [new InputRequirement(typeof(Painted), ["fake"])]);

    private static void AssertSchema(string expected, string field)
    {
        var schema = new JsonRuleSchemaProvider()
            .DescribeContext(new ContextSchemaDescriptor("fake", "Fake", typeof(Painted)));

        var actual = schema["properties"]![field]!;
        Assert.True(
            System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(expected), actual),
            actual.ToJsonString());
    }

    private enum Color
    {
        Red,
        Green,
        Blue,
    }

    [Flags]
    private enum Access
    {
        None = 0,
        Read = 1,
        Write = 2,
    }

    [JsonConverter(typeof(JsonNumberEnumConverter<Level>))]
    private enum Level
    {
        Low,
        High,
    }

    [JsonConverter(typeof(MoodConverter))]
    private enum Mood
    {
        Calm,
    }

    private sealed class MoodConverter : JsonConverter<Mood>
    {
        public override Mood Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            Mood.Calm;

        public override void Write(Utf8JsonWriter writer, Mood value, JsonSerializerOptions options) =>
            writer.WriteStringValue("calm");
    }

    // With number handling on the type, its enum members are checked as whole values.
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    private sealed record LooselyNumbered
    {
        public Color Color { get; init; }

        public IReadOnlyList<Color> Colors { get; init; } = [];

        public IReadOnlyDictionary<string, Color> ByName { get; init; } = new Dictionary<string, Color>();
    }

    private sealed record Painted
    {
        public Color Color { get; init; }

        public Color? Maybe { get; init; }

        public IReadOnlyList<Color> Colors { get; init; } = [];

        public IReadOnlyList<Color?> Maybes { get; init; } = [];

        public IReadOnlyDictionary<string, Color> ByName { get; init; } = new Dictionary<string, Color>();

        public IReadOnlyDictionary<Color, int> ByColor { get; init; } = new Dictionary<Color, int>();

        [JsonConverter(typeof(JsonStringEnumConverter<Color>))]
        public Color Converted { get; init; }

        public LooselyNumbered Loose { get; init; } = new();

        public Access Access { get; init; }

        public Level Level { get; init; }

        public Mood Mood { get; init; }
    }
}
