using System.Text.Json;
using RuleStudio.Domain;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>Rows as Studio writes them.</summary>
internal static class Entities
{
    // PostgreSQL keeps microseconds, so a time with no finer part comes back equal.
    public static readonly DateTimeOffset Now = new(2026, 11, 28, 10, 30, 15, 123, 456, TimeSpan.Zero);

    public static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 256 });
        return document.RootElement.Clone();
    }

    public static RuleSet RuleSet(string id = "loan") => new()
    {
        Id = id,
        Name = "Loan eligibility",
        Description = "Can the applicant get a loan?",
        ContextSchema = "loan-application",
        CreatedAt = Now,
        CreatedBy = "ann",
    };

    public static RuleSetDraft Draft(CanvasGraph? graph = null) => new()
    {
        RuleSetId = "loan",
        Graph = graph ?? CanvasGraph.Empty("loan-application"),
        UpdatedAt = Now,
        UpdatedBy = "ann",
    };

    public static RuleSetVersion Version(JsonElement expression, CanvasGraph graph) => new()
    {
        RuleSetId = "loan",
        Version = 1,
        ContextSchema = "loan-application",
        EvaluationMode = EvaluationModes.ShortCircuit,
        Expression = expression,
        Graph = graph,
        Status = RuleSetVersionStatus.Published,
        Comment = "First version",
        PublishedAt = Now,
        PublishedBy = "pat",
    };

    /// <summary>A graph with every kind of node: an AND over a condition and a code rule.</summary>
    public static CanvasGraph Graph() => new(
        CanvasGraph.CurrentSchemaVersion,
        "loan-application",
        EvaluationModes.Full,
        [
            new("decision", GraphNodeTypes.Decision, new(980, 200.5), null, null, null, null),
            new("n-and", GraphNodeTypes.Gate, new(780, 200), GateOperators.And, null, null, null),
            new("n-adult", GraphNodeTypes.Condition, new(60, 40), null, new("applicant.is-adult", 2), null, null),
            new("n-country", GraphNodeTypes.CodeRule, new(-60, 160), null, null, "applicant.country-in",
                Json("""{ "countries": ["BE", "LU", "FR"] }""")),
        ],
        [
            new("e1", "n-and", "decision", null),
            new("e2", "n-adult", "n-and", 10),
            new("e3", "n-country", "n-and", 20),
        ]);

    public static string Text(CanvasGraph graph) => JsonSerializer.Serialize(graph, JsonSerializerOptions.Web);
}
