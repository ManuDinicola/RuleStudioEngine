using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence;

/// <summary>
/// How the <c>jsonb</c> columns are converted and compared. A built expression is deeper than the default JSON depth
/// of 64, so both directions allow <see cref="ExpressionBuilder.MaxJsonDepth"/>.
/// </summary>
internal static class JsonColumns
{
    public const string Type = "jsonb";

    private static readonly JsonDocumentOptions ReadOptions = new() { MaxDepth = ExpressionBuilder.MaxJsonDepth };

    public static ValueConverter<JsonElement, string> ElementConverter { get; } =
        new(element => element.GetRawText(), text => Parse(text));

    // An element cannot change, so it is its own snapshot.
    public static ValueComparer<JsonElement> ElementComparer { get; } = new(
        (left, right) => left.GetRawText() == right.GetRawText(),
        element => element.GetRawText().GetHashCode(StringComparison.Ordinal),
        element => element);

    public static ValueConverter<CanvasGraph, string> GraphConverter { get; } =
        new(graph => Write(graph), text => Read(text));

    // The graph's lists compare by reference and may be changed in place, so graphs are compared and copied as JSON.
    public static ValueComparer<CanvasGraph> GraphComparer { get; } = new(
        (left, right) => Same(left, right),
        graph => Write(graph).GetHashCode(StringComparison.Ordinal),
        graph => Read(Write(graph)));

    private static JsonElement Parse(string text)
    {
        using var document = JsonDocument.Parse(text, ReadOptions);
        return document.RootElement.Clone();
    }

    private static bool Same(CanvasGraph? left, CanvasGraph? right) =>
        ReferenceEquals(left, right) || (left is not null && right is not null && Write(left) == Write(right));

    private static string Write(CanvasGraph graph) =>
        JsonSerializer.Serialize(graph, ExpressionBuilder.SerializerOptions);

    private static CanvasGraph Read(string text) =>
        JsonSerializer.Deserialize<CanvasGraph>(text, ExpressionBuilder.SerializerOptions)
            ?? throw new JsonException("A graph column holds the JSON value null.");
}
